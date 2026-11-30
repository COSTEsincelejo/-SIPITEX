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
/// PR 3 (C7, C8, C9): la calidad mueve solo las unidades inspeccionadas y cada prenda sigue a su unidad.
/// </summary>
public class CalidadPorUnidadesTests
{
    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IPrendaTrazableRepository> _prendasRepo = new();
    private readonly ProductionOrder _order;
    private readonly ProductionOrderStage _confeccion;
    private readonly ProductionOrderStage _calidad;
    private readonly ProductionOrderStage _terminado;
    private readonly List<PrendaTrazable> _prendas;

    public CalidadPorUnidadesTests()
    {
        _order = new ProductionOrder
        {
            Id = 1, OrderNumber = "OP-101", ProductName = "Camisa", TotalQuantity = 10,
            Status = OrderStatus.EnProceso, MaterialsStatus = OrderMaterialsStatus.ListaParaProduccion,
            EstadoProducto = EstadoProducto.Calidad
        };
        // 4 unidades en Confección, 6 en Control de Calidad, 0 en Terminado.
        _confeccion = new ProductionOrderStage
        {
            Id = 3, ProductionOrderId = 1, Name = "Confección", SortOrder = 3,
            QuantityReceived = 10, QuantitySent = 6, Status = ProductionStageStatus.Finalizado,
            CompletedAtUtc = DateTime.UtcNow
        };
        _calidad = new ProductionOrderStage
        {
            Id = 4, ProductionOrderId = 1, Name = "Control de Calidad", SortOrder = 4,
            QuantityReceived = 6, Status = ProductionStageStatus.EnProceso
        };
        _terminado = new ProductionOrderStage
        {
            Id = 5, ProductionOrderId = 1, Name = "Terminado", SortOrder = 5
        };
        _prendas = Enumerable.Range(1, 10)
            .Select(i => new PrendaTrazable
            {
                Id = i, Codigo = $"SIP-OP-101-{i:0000}", ProductionOrderId = 1, Estado = EstadoProducto.Confeccion
            })
            .ToList();

        _orders.Setup(o => o.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_order);
        _flow.Setup(f => f.GetStagesByOrderAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([_confeccion, _calidad, _terminado]);
        _flow.Setup(f => f.GetStageByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(_confeccion);
        _flow.Setup(f => f.GetStageByIdAsync(4, It.IsAny<CancellationToken>())).ReturnsAsync(_calidad);
        _flow.Setup(f => f.GetStageByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(_terminado);
        _prendasRepo.Setup(r => r.GetByOrderForUpdateAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_prendas);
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

    private int Contar(EstadoProducto estado) => _prendas.Count(p => p.Estado == estado);

    [Fact]
    public async Task Aprobada_PasaSoloLasUnidadesInspeccionadasATerminado()
    {
        var result = await CreateSut().ApplyQualityResultAsync(
            1, 4, QualityResult.Aprobada, null, 1, "Admin", UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.Equal(4, _calidad.QuantitySent);
        Assert.Equal(4, _terminado.QuantityReceived);
        Assert.Equal(4, Contar(EstadoProducto.ProductoTerminado));
        Assert.Equal(2, Contar(EstadoProducto.Calidad));
        Assert.Equal(4, Contar(EstadoProducto.Confeccion));
    }

    [Fact]
    public async Task Reproceso_DevuelveSoloEsasUnidadesAConfeccionYReabreLaEtapa()
    {
        var result = await CreateSut().ApplyQualityResultAsync(
            1, 2, QualityResult.Reproceso, "Costura irregular", 1, "Admin", UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.Equal(4, _calidad.QuantityAvailable);
        Assert.Equal(6, _confeccion.QuantityAvailable);
        Assert.Equal(ProductionStageStatus.EnProceso, _confeccion.Status);
        Assert.Null(_confeccion.CompletedAtUtc);
        Assert.Equal(4, Contar(EstadoProducto.Calidad));
        Assert.Equal(6, Contar(EstadoProducto.Confeccion));
        _flow.Verify(f => f.AddMovementAsync(
            It.Is<ProductionOrderStageMovement>(m => m.MovementType == "Return" && m.Quantity == 2
                                                    && m.FromStageId == 4 && m.ToStageId == 3),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rechazada_EsMermaYNoCuentaParaLaMeta()
    {
        var result = await CreateSut().ApplyQualityResultAsync(
            1, 1, QualityResult.Rechazada, "Tela rota", 1, "Admin", UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.Equal(1, _calidad.QuantityWithdrawn);
        Assert.Equal(5, _calidad.QuantityAvailable);
        Assert.Equal(0, _terminado.QuantityReceived);
        Assert.Equal(0, _order.ProducedQuantity);
    }

    [Fact]
    public async Task MasUnidadesQueLasDeCalidad_Falla()
    {
        var result = await CreateSut().ApplyQualityResultAsync(
            1, 7, QualityResult.Aprobada, null, 1, "Admin", UserRoles.Administrador);

        Assert.False(result.Success);
        Assert.Contains("6 unidades", result.Message);
        Assert.Equal(0, _calidad.QuantitySent);
    }

    [Fact]
    public async Task EnviarDesdeCalidadSinInspeccion_Falla()
    {
        var result = await CreateSut().SendToNextAsync(
            new SendToNextStageDto(4, 2, null), 1, "Admin", UserRoles.Administrador);

        Assert.False(result.Success);
        Assert.Contains("inspección", result.Message);
        Assert.Equal(0, _calidad.QuantitySent);
    }

    [Fact]
    public async Task RecibirEnBodega_LasPrendasRecibidasQuedanComoProductoTerminado()
    {
        _calidad.QuantitySent = 6;
        _terminado.QuantityReceived = 6;
        _flow.Setup(f => f.GetFinishedGoodAsync("Camisa", It.IsAny<CancellationToken>()))
            .ReturnsAsync((FinishedGoodStock?)null);

        var result = await CreateSut().PartialInventoryInAsync(
            new PartialInventoryInDto(1, 5, 3, null), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.True(result.Success, result.Message);
        Assert.Equal(3, _order.ProducedQuantity);
        // 3 recibidas + 3 aún en Terminado = 6 prendas como producto terminado; 4 siguen en Confección.
        Assert.Equal(6, Contar(EstadoProducto.ProductoTerminado));
        Assert.Equal(4, Contar(EstadoProducto.Confeccion));
    }
}
