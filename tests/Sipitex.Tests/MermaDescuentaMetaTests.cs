using Moq;
using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Tests;

/// <summary>
/// La merma (rechazadas en calidad) y los retiros descuentan la meta: la orden se finaliza
/// cuando lo recibido en bodega cubre la cantidad total menos esas unidades perdidas.
/// </summary>
public class MermaDescuentaMetaTests
{
    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IPrendaTrazableRepository> _prendasRepo = new();
    private readonly ProductionOrder _order;
    private readonly ProductionOrderStage _calidad;
    private readonly ProductionOrderStage _terminado;
    private readonly List<ProductionOrderStageMovement> _movimientosGuardados = [];

    public MermaDescuentaMetaTests()
    {
        _order = new ProductionOrder
        {
            Id = 1, OrderNumber = "OP-200", ProductName = "Camisa", TotalQuantity = 10,
            Status = OrderStatus.EnProceso, MaterialsStatus = OrderMaterialsStatus.ListaParaProduccion,
            EstadoProducto = EstadoProducto.Calidad
        };
        _calidad = new ProductionOrderStage
        {
            Id = 4, ProductionOrderId = 1, Name = "Control de Calidad", SortOrder = 4,
            Status = ProductionStageStatus.EnProceso
        };
        _terminado = new ProductionOrderStage
        {
            Id = 5, ProductionOrderId = 1, Name = "Terminado", SortOrder = 5,
            Status = ProductionStageStatus.EnProceso
        };

        _orders.Setup(o => o.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_order);
        _flow.Setup(f => f.GetStagesByOrderAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([_calidad, _terminado]);
        _flow.Setup(f => f.GetStageByIdAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync(_calidad);
        _flow.Setup(f => f.GetStageByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(_terminado);
        _flow.Setup(f => f.GetMovementsByOrderAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => _movimientosGuardados.ToList());
        _flow.Setup(f => f.GetFinishedGoodAsync("Camisa", It.IsAny<CancellationToken>()))
            .ReturnsAsync((FinishedGoodStock?)null);
        _prendasRepo.Setup(r => r.GetByOrderForUpdateAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PrendaTrazable>());
    }

    private ProductionFlowService CreateSut()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var lifecycle = new ProductLifecycleService(
            new ProductStateMachine(), _orders.Object, _prendasRepo.Object, _flow.Object,
            new Mock<IActivityLogService>().Object, uow.Object);
        return new ProductionFlowService(
            _orders.Object, _flow.Object,
            new Mock<IOrderMaterialRequirementRepository>().Object,
            new Mock<IProductionOrderBomSnapshotRepository>().Object,
            new Mock<IBomRepository>().Object,
            new Mock<IUserRepository>().Object,
            new Mock<IMaterialRepository>().Object,
            new Mock<IStockMovementRepository>().Object,
            uow.Object,
            lifecycle,
            NullLogger<ProductionFlowService>.Instance);
    }

    private void MermaYaRegistrada(int unidades) =>
        _movimientosGuardados.Add(new ProductionOrderStageMovement
        {
            ProductionOrderId = 1, FromStageId = 4, MovementType = "Withdraw", Quantity = unidades
        });

    [Fact]
    public async Task RecibirLoQueQueda_TrasMerma_FinalizaLaOrden()
    {
        // 10 de meta: 1 rechazada antes, 8 ya recibidas, 1 esperando en Terminado.
        MermaYaRegistrada(1);
        _order.ProducedQuantity = 8;
        _terminado.QuantityReceived = 9;
        _terminado.QuantityWithdrawn = 8;

        var result = await CreateSut().PartialInventoryInAsync(
            new PartialInventoryInDto(1, 5, 1, null), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.True(result.Success, result.Message);
        Assert.Equal(9, _order.ProducedQuantity);
        Assert.Equal(OrderStatus.Finalizada, _order.Status);
        _flow.Verify(f => f.AddHistoryAsync(
            It.Is<ProductionOrderHistoryEntry>(h => h.Message.Contains("9 recibidas de 10")
                                                    && h.Message.Contains("1 por merma")),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RechazarLaUltimaUnidad_ConTodoLoDemasRecibido_FinalizaLaOrden()
    {
        // 9 ya recibidas en bodega y la última unidad sale rechazada en calidad.
        _order.ProducedQuantity = 9;
        _calidad.QuantityReceived = 10;
        _calidad.QuantitySent = 9;

        var result = await CreateSut().ApplyQualityResultAsync(
            1, 1, QualityResult.Rechazada, "Tela rota", 1, "Admin", UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.Equal(9, _order.ProducedQuantity);
        Assert.Equal(OrderStatus.Finalizada, _order.Status);
    }

    [Fact]
    public async Task ConUnidadesTodaviaEnProceso_LaOrdenSigueAbierta()
    {
        // 1 rechazada, 5 recibidas, 1 más por recibir y 3 aún en calidad: falta producción.
        MermaYaRegistrada(1);
        _order.ProducedQuantity = 5;
        _calidad.QuantityReceived = 9;
        _calidad.QuantitySent = 6;
        _calidad.QuantityWithdrawn = 0;
        _terminado.QuantityReceived = 6;
        _terminado.QuantityWithdrawn = 5;

        var result = await CreateSut().PartialInventoryInAsync(
            new PartialInventoryInDto(1, 5, 1, null), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.True(result.Success, result.Message);
        Assert.Equal(6, _order.ProducedQuantity);
        Assert.Equal(OrderStatus.EnProceso, _order.Status);
    }

    [Fact]
    public async Task SinMerma_SeFinalizaAlRecibirLaMetaCompleta()
    {
        _order.ProducedQuantity = 7;
        _terminado.QuantityReceived = 10;
        _terminado.QuantityWithdrawn = 7;

        var result = await CreateSut().PartialInventoryInAsync(
            new PartialInventoryInDto(1, 5, 3, null), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.True(result.Success, result.Message);
        Assert.Equal(10, _order.ProducedQuantity);
        Assert.Equal(OrderStatus.Finalizada, _order.Status);
    }
}
