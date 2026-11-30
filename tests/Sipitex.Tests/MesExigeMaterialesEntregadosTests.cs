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
/// C3: las operaciones MES exigen la misma regla que «Registrar producción»:
/// materiales entregados por completo (o una orden antigua sin líneas de bodega).
/// </summary>
public class MesExigeMaterialesEntregadosTests
{
    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IProductLifecycleService> _lifecycle = new();

    private ProductionFlowService CreateSut(ProductionOrder order)
    {
        var from = new ProductionOrderStage
        {
            Id = 10, ProductionOrderId = order.Id, Name = "Trazo", SortOrder = 1,
            QuantityReceived = 50, Status = ProductionStageStatus.EnProceso
        };
        var to = new ProductionOrderStage
        {
            Id = 11, ProductionOrderId = order.Id, Name = "Corte", SortOrder = 2,
            Status = ProductionStageStatus.Pendiente
        };
        _flow.Setup(f => f.GetStageByIdAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(from);
        _flow.Setup(f => f.GetStagesByOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync([from, to]);
        _orders.Setup(o => o.GetByIdAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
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

    private static ProductionOrder Orden(OrderMaterialsStatus materiales) => new()
    {
        Id = 1,
        OrderNumber = "OP-001",
        ProductName = "Camisa",
        TotalQuantity = 50,
        Status = OrderStatus.EnProceso,
        MaterialsStatus = materiales
    };

    [Theory]
    [InlineData(OrderMaterialsStatus.PendienteRevisionPlantaInventario)]
    [InlineData(OrderMaterialsStatus.MaterialesValidados)]
    [InlineData(OrderMaterialsStatus.EntregaParcial)]
    public async Task SendToNext_SinEntregaCompleta_Falla(OrderMaterialsStatus materiales)
    {
        var sut = CreateSut(Orden(materiales));

        var result = await sut.SendToNextAsync(
            new SendToNextStageDto(10, 5, null),
            actorUserId: 1, actorName: "Admin", actorRole: UserRoles.Administrador);

        Assert.False(result.Success);
        Assert.Contains("materiales", result.Message, StringComparison.OrdinalIgnoreCase);
        _flow.Verify(f => f.AddMovementAsync(It.IsAny<ProductionOrderStageMovement>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(OrderMaterialsStatus.ListaParaProduccion)]
    [InlineData(OrderMaterialsStatus.NoAplica)]
    public async Task SendToNext_ConEntregaCompletaOOrdenAntigua_Funciona(OrderMaterialsStatus materiales)
    {
        var sut = CreateSut(Orden(materiales));

        var result = await sut.SendToNextAsync(
            new SendToNextStageDto(10, 5, null),
            actorUserId: 1, actorName: "Admin", actorRole: UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
    }

    [Fact]
    public async Task PartialInventoryIn_SinEntregaCompleta_Falla()
    {
        var sut = CreateSut(Orden(OrderMaterialsStatus.EntregaParcial));

        var result = await sut.PartialInventoryInAsync(
            new PartialInventoryInDto(1, 10, 5, null),
            actorUserId: 1, actorName: "Admin", actorRole: UserRoles.Administrador);

        Assert.False(result.Success);
        _flow.Verify(f => f.AddFinishedGoodMovementAsync(It.IsAny<FinishedGoodMovement>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
