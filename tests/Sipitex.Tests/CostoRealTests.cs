using Moq;
using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Tests;

/// <summary>
/// PR 4 (C5, C12): el costo de la orden refleja el precio con el que salió cada material.
/// </summary>
public class CostoRealTests
{
    private static Mock<IUnitOfWork> UowQueEjecuta()
    {
        var uow = new Mock<IUnitOfWork>();
        uow.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task>, CancellationToken>((action, ct) => action(ct));
        return uow;
    }

    [Fact]
    public async Task Consumo_TomaElCostoDeLaEntrega_AunqueDespuesCambieElPromedio()
    {
        var material = new Material { Id = 5, Name = "Tela", Stock = 30, CostoPromedioPonderado = 8, Unit = MaterialUnit.Metros };
        var order = new ProductionOrder
        {
            Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso,
            MaterialsStatus = OrderMaterialsStatus.MaterialesValidados
        };
        var line = new ProductionOrderMaterialRequirement
        {
            Id = 9, ProductionOrderId = 1, MaterialId = 5, Material = material,
            QuantityRequired = 10, Unit = MaterialUnit.Metros
        };
        var consumos = new List<ConsumoMaterial>();

        var orders = new Mock<IProductionOrderRepository>();
        orders.Setup(o => o.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        var reqs = new Mock<IOrderMaterialRequirementRepository>();
        reqs.Setup(r => r.GetByOrderIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync([line]);
        var materials = new Mock<IMaterialRepository>();
        materials.Setup(m => m.GetByIdAsync(5, It.IsAny<CancellationToken>())).ReturnsAsync(material);
        var users = new Mock<IUserRepository>();
        users.Setup(u => u.GetByIdAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new User { Id = 7, Nombre = "Ana" });
        var consumosRepo = new Mock<IConsumoMaterialRepository>();
        consumosRepo.Setup(r => r.GetByOrderIdAsync(1, It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult<IReadOnlyList<ConsumoMaterial>>(consumos.ToList()));
        consumosRepo.Setup(r => r.AddAsync(It.IsAny<ConsumoMaterial>(), It.IsAny<CancellationToken>()))
            .Callback<ConsumoMaterial, CancellationToken>((c, _) => consumos.Add(c))
            .Returns(Task.CompletedTask);
        var uow = UowQueEjecuta();

        var entrega = new OrderMaterialService(
            orders.Object, reqs.Object, materials.Object,
            new Mock<IProductionOrderBomSnapshotRepository>().Object,
            new Mock<IStockMovementRepository>().Object, uow.Object);
        var consumo = new MaterialConsumptionService(
            consumosRepo.Object, orders.Object, materials.Object, users.Object, reqs.Object,
            new MaterialConsumptionCostService(), uow.Object);

        // Dos entregas a precios distintos: 4 m a 8 y 6 m a 13 → promedio de la línea 11.
        Assert.True((await entrega.DeliverAsync(
            new DeliverOrderMaterialsDto(1, [new DeliverOrderMaterialItemDto(9, 4)], null), 3)).Success);
        material.CostoPromedioPonderado = 13;
        Assert.True((await entrega.DeliverAsync(
            new DeliverOrderMaterialsDto(1, [new DeliverOrderMaterialItemDto(9, 6)], null), 3)).Success);
        Assert.Equal(11m, line.CostoUnitarioEntrega);

        // Después entra una compra cara; el consumo sigue con el costo de lo entregado.
        material.CostoPromedioPonderado = 50;
        var usado = await consumo.RegisterAsync(new RegisterConsumoMaterialDto(1, 5, 10, 7));

        Assert.True(usado.Success, usado.Message);
        Assert.Equal(11m, Assert.Single(consumos).CostoUnitarioAlMomento);
    }

    private static DetalleSolicitudMaterial Detalle(int? productionOrderId)
    {
        var material = new Material { Id = 5, Name = "Hilo", Stock = 100, CostoPromedioPonderado = 2.5m, Unit = MaterialUnit.Unidades };
        var solicitud = new SolicitudMaterial
        {
            Id = 20, Codigo = "SOL-0001", FichaId = 1, SolicitanteId = 2,
            Estado = SolicitudMaterialEstado.Pendiente, ProductionOrderId = productionOrderId
        };
        var detalle = new DetalleSolicitudMaterial
        {
            Id = 1, SolicitudMaterialId = 20, SolicitudMaterial = solicitud,
            MaterialId = 5, Material = material, CantidadSolicitada = 40,
            EstadoItem = DetalleSolicitudEstado.Pendiente
        };
        solicitud.Detalles.Add(detalle);
        return detalle;
    }

    private static (SolicitudMaterialApprovalService Sut, List<ConsumoMaterial> Consumos, List<StockMovement> Movs)
        CrearAprobacion(DetalleSolicitudMaterial detalle)
    {
        var solicitudes = new Mock<ISolicitudMaterialRepository>();
        solicitudes.Setup(r => r.GetDetalleByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(detalle);
        var consumos = new List<ConsumoMaterial>();
        var consumosRepo = new Mock<IConsumoMaterialRepository>();
        consumosRepo.Setup(r => r.AddAsync(It.IsAny<ConsumoMaterial>(), It.IsAny<CancellationToken>()))
            .Callback<ConsumoMaterial, CancellationToken>((c, _) => consumos.Add(c))
            .Returns(Task.CompletedTask);
        var movs = new List<StockMovement>();
        var stock = new Mock<IStockMovementRepository>();
        stock.Setup(s => s.AddAsync(It.IsAny<StockMovement>(), It.IsAny<CancellationToken>()))
            .Callback<StockMovement, CancellationToken>((m, _) => movs.Add(m))
            .Returns(Task.CompletedTask);
        var sut = new SolicitudMaterialApprovalService(
            solicitudes.Object, new Mock<IMaterialRepository>().Object, stock.Object,
            new Mock<ICodigoGeneradorService>().Object, new Mock<IAlertService>().Object,
            UowQueEjecuta().Object, consumosRepo.Object);
        return (sut, consumos, movs);
    }

    [Fact]
    public async Task SolicitudConOrden_SeCargaAlCostoDeLaOrden_ConElCostoDelMovimiento()
    {
        var (sut, consumos, movs) = CrearAprobacion(Detalle(productionOrderId: 7));

        var result = await sut.ApproveDetalleAsync(1, 40, resueltoPorId: 9);

        Assert.True(result.Success, result.Message);
        var mov = Assert.Single(movs);
        Assert.Equal(2.5m, mov.CostoUnitario);
        var cargo = Assert.Single(consumos);
        Assert.Equal(7, cargo.ProductionOrderId);
        Assert.Equal(20, cargo.SolicitudMaterialId);
        Assert.Null(cargo.OrderMaterialRequirementId);
        Assert.Equal(40m, cargo.Cantidad);
        Assert.Equal(2.5m, cargo.CostoUnitarioAlMomento);
        Assert.Equal(9, cargo.ResponsableUserId);
    }

    [Fact]
    public async Task SolicitudSinOrden_NoSeCargaANingunaOrden()
    {
        var (sut, consumos, movs) = CrearAprobacion(Detalle(productionOrderId: null));

        var result = await sut.ApproveDetalleAsync(1, 40, resueltoPorId: 9);

        Assert.True(result.Success, result.Message);
        Assert.Equal(2.5m, Assert.Single(movs).CostoUnitario);
        Assert.Empty(consumos);
    }

    [Fact]
    public void Disponibilidad_IgnoraLoCargadoDesdeSolicitudes()
    {
        var linea = new ProductionOrderMaterialRequirement { Id = 9, MaterialId = 5, QuantityDelivered = 10 };
        var consumos = new[]
        {
            new ConsumoMaterial { MaterialId = 5, OrderMaterialRequirementId = 9, Cantidad = 3 },
            new ConsumoMaterial { MaterialId = 5, SolicitudMaterialId = 20, Cantidad = 40 }
        };

        var totales = DisponibilidadMaterialOrden.DelMaterial([linea], consumos);

        Assert.Equal(3m, totales.Consumido);
        Assert.Equal(7m, totales.Disponible);
    }
}
