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
/// PR 2 (C1, C2, C6): un solo camino de producción.
/// Fichas solo registran la sesión; el producto terminado lo recibe la bodega desde la última etapa.
/// </summary>
public class CaminoUnicoProduccionTests
{
    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IProductLifecycleService> _lifecycle = new();

    private ProductionFlowService CreateFlowSut()
    {
        _lifecycle.Setup(l => l.AlignWithStageAsync(
                It.IsAny<ProductionOrder>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return new ProductionFlowService(
            _orders.Object, _flow.Object,
            new Mock<IOrderMaterialRequirementRepository>().Object,
            new Mock<IProductionOrderBomSnapshotRepository>().Object,
            new Mock<IBomRepository>().Object,
            new Mock<IUserRepository>().Object,
            new Mock<IMaterialRepository>().Object,
            new Mock<IStockMovementRepository>().Object,
            new Mock<IUnitOfWork>().Object,
            _lifecycle.Object,
            NullLogger<ProductionFlowService>.Instance);
    }

    private (ProductionOrder Order, ProductionOrderStage Confeccion, ProductionOrderStage Terminado) Preparar()
    {
        var order = new ProductionOrder
        {
            Id = 2, OrderNumber = "OP-102", ProductName = "Camisa",
            TotalQuantity = 20, ProducedQuantity = 0,
            Status = OrderStatus.EnProceso,
            MaterialsStatus = OrderMaterialsStatus.ListaParaProduccion
        };
        var confeccion = new ProductionOrderStage
        {
            Id = 3, ProductionOrderId = 2, Name = "Confección", SortOrder = 3, QuantityReceived = 10
        };
        var terminado = new ProductionOrderStage
        {
            Id = 5, ProductionOrderId = 2, Name = "Terminado", SortOrder = 5, QuantityReceived = 10
        };
        _orders.Setup(o => o.GetByIdAsync(2, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        _flow.Setup(f => f.GetStageByIdAsync(3, It.IsAny<CancellationToken>())).ReturnsAsync(confeccion);
        _flow.Setup(f => f.GetStageByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(terminado);
        _flow.Setup(f => f.GetStagesByOrderAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([confeccion, terminado]);
        _flow.Setup(f => f.GetFinishedGoodAsync("Camisa", It.IsAny<CancellationToken>()))
            .ReturnsAsync((FinishedGoodStock?)null);
        return (order, confeccion, terminado);
    }

    [Theory]
    [InlineData(UserRoles.EncargadoDeBodega)]
    [InlineData(UserRoles.Administrador)]
    public async Task RecibirTerminado_DesdeUltimaEtapa_LoHaceLaBodega(string rol)
    {
        var (order, _, terminado) = Preparar();

        var result = await CreateFlowSut().PartialInventoryInAsync(
            new PartialInventoryInDto(2, 5, 4, null), 8, "Bodega", rol);

        Assert.True(result.Success, result.Message);
        Assert.Equal(4, terminado.QuantityWithdrawn);
        Assert.Equal(4, order.ProducedQuantity);
    }

    [Fact]
    public async Task RecibirTerminado_Instructor_EsRechazado()
    {
        var (order, _, terminado) = Preparar();

        var result = await CreateFlowSut().PartialInventoryInAsync(
            new PartialInventoryInDto(2, 5, 4, null), 10, "Laura", UserRoles.Instructor);

        Assert.False(result.Success);
        Assert.Contains("bodega", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, terminado.QuantityWithdrawn);
        Assert.Equal(0, order.ProducedQuantity);
    }

    [Fact]
    public async Task RecibirTerminado_DesdeEtapaIntermedia_EsRechazado()
    {
        var (order, confeccion, _) = Preparar();

        var result = await CreateFlowSut().PartialInventoryInAsync(
            new PartialInventoryInDto(2, 3, 4, null), 1, "Admin", UserRoles.Administrador);

        Assert.False(result.Success);
        Assert.Contains("Terminado", result.Message, StringComparison.Ordinal);
        Assert.Equal(0, confeccion.QuantityWithdrawn);
        Assert.Equal(0, order.ProducedQuantity);
        _flow.Verify(f => f.AddFinishedGoodMovementAsync(It.IsAny<FinishedGoodMovement>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReingresoDeProducto_DesdeEtapaIntermedia_EsRechazado()
    {
        var (order, confeccion, _) = Preparar();

        var result = await CreateFlowSut().RegisterStageReentryAsync(
            new StageReentryDto(2, 3, 4, MaterialId: null, Observations: null),
            8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.False(result.Success);
        Assert.Equal(0, confeccion.QuantityWithdrawn);
        Assert.Equal(0, order.ProducedQuantity);
    }

    [Fact]
    public async Task SesionDeFicha_GuardaLaSesionYNoAvanzaLaOrden()
    {
        var fichas = new Mock<IFichaRepository>();
        var sessions = new Mock<IProductionSessionRepository>();
        var orderService = new Mock<IProductionOrderService>();
        var uow = new Mock<IUnitOfWork>();
        var order = new ProductionOrder { Id = 1, Status = OrderStatus.EnProceso, TotalQuantity = 10 };
        fichas.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ficha { Id = 2, NumeroGrupo = "F2" });
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        var sut = new FichaService(fichas.Object, _orders.Object, sessions.Object,
            new Mock<IUserRepository>().Object, orderService.Object, uow.Object);

        var result = await sut.RegisterSessionAsync(
            new RegisterProductionDto(1, 2, 5, "Grupo mañana"),
            registeredByUserId: 1, viewerRole: UserRoles.Administrador, viewerName: "Admin");

        Assert.True(result.Success, result.Message);
        Assert.Equal(0, order.ProducedQuantity);
        sessions.Verify(r => r.AddAsync(It.Is<ProductionSession>(s => s.Units == 5), It.IsAny<CancellationToken>()), Times.Once);
        orderService.Verify(s => s.RegisterProductionAsync(
            It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SesionDeFicha_ConOrdenPendiente_EsRechazada()
    {
        var fichas = new Mock<IFichaRepository>();
        var sessions = new Mock<IProductionSessionRepository>();
        fichas.Setup(r => r.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Ficha { Id = 2, NumeroGrupo = "F2" });
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, Status = OrderStatus.Pendiente });
        var sut = new FichaService(fichas.Object, _orders.Object, sessions.Object,
            new Mock<IUserRepository>().Object, new Mock<IProductionOrderService>().Object, new Mock<IUnitOfWork>().Object);

        var result = await sut.RegisterSessionAsync(
            new RegisterProductionDto(1, 2, 5), registeredByUserId: 1, viewerRole: UserRoles.Administrador);

        Assert.False(result.Success);
        sessions.Verify(r => r.AddAsync(It.IsAny<ProductionSession>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
