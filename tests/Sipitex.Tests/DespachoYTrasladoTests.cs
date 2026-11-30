using Moq;
using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Tests;

/// <summary>
/// PR 5 (C10, C11): despacho de producto terminado y traslado real entre plantas.
/// </summary>
public class DespachoYTrasladoTests
{
    // ---------- C10: despacho ----------

    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IPrendaTrazableRepository> _prendas = new();
    private readonly List<FinishedGoodMovement> _fgMovs = [];
    private readonly FinishedGoodStock _fg = new() { Id = 1, ProductName = "Camisa", Stock = 6 };
    private readonly ProductionOrder _order = new()
    {
        Id = 1, OrderNumber = "OP-101", ProductName = "Camisa", TotalQuantity = 10,
        ProducedQuantity = 6, Status = OrderStatus.EnProceso
    };
    private readonly List<PrendaTrazable> _lista;

    public DespachoYTrasladoTests()
    {
        _lista = Enumerable.Range(1, 10).Select(i => new PrendaTrazable
        {
            Id = i, Codigo = $"SIP-OP-101-{i:0000}", ProductionOrderId = 1,
            Estado = i <= 6 ? EstadoProducto.ProductoTerminado : EstadoProducto.Confeccion
        }).ToList();
        _orders.Setup(o => o.GetByIdAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_order);
        _flow.Setup(f => f.GetFinishedGoodAsync("Camisa", It.IsAny<CancellationToken>())).ReturnsAsync(_fg);
        _flow.Setup(f => f.GetFinishedGoodMovementsByOrderAsync(1, It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult<IReadOnlyList<FinishedGoodMovement>>(_fgMovs.ToList()));
        _flow.Setup(f => f.AddFinishedGoodMovementAsync(It.IsAny<FinishedGoodMovement>(), It.IsAny<CancellationToken>()))
            .Callback<FinishedGoodMovement, CancellationToken>((m, _) => _fgMovs.Add(m))
            .Returns(Task.CompletedTask);
        _prendas.Setup(r => r.GetByOrderForUpdateAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(_lista);
    }

    private DespachoService Despacho() =>
        new(_orders.Object, _flow.Object, _prendas.Object, new Mock<IUnitOfWork>().Object);

    [Fact]
    public async Task Despachar_RestaProductoTerminadoYLlevaLasPrendasAVentaEntrega()
    {
        var result = await Despacho().DespacharAsync(
            new DespachoDto(1, 4, "Coordinación académica"), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.True(result.Success, result.Message);
        Assert.Equal(2, _fg.Stock);
        var mov = Assert.Single(_fgMovs);
        Assert.Equal(-4, mov.Quantity);
        Assert.Contains("Coordinación académica", mov.Observations);
        Assert.Equal(4, _lista.Count(p => p.Estado == EstadoProducto.VentaEntrega));
        Assert.Equal(2, _lista.Count(p => p.Estado == EstadoProducto.ProductoTerminado));
        var resumen = await Despacho().GetResumenAsync(1);
        Assert.Equal(new DespachoResumenDto(6, 4, 2), resumen);
    }

    [Fact]
    public async Task Despachar_MasDeLoRecibido_Falla()
    {
        var result = await Despacho().DespacharAsync(
            new DespachoDto(1, 7, "Cliente"), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.False(result.Success);
        Assert.Equal(6, _fg.Stock);
        Assert.Empty(_fgMovs);
    }

    [Fact]
    public async Task Despachar_Instructor_EsRechazado()
    {
        var result = await Despacho().DespacharAsync(
            new DespachoDto(1, 1, "Cliente"), 10, "Laura", UserRoles.Instructor);

        Assert.False(result.Success);
        Assert.Empty(_fgMovs);
    }

    [Fact]
    public async Task Despachar_SinDestino_Falla()
    {
        var result = await Despacho().DespacharAsync(
            new DespachoDto(1, 1, "  "), 8, "Bodega", UserRoles.EncargadoDeBodega);

        Assert.False(result.Success);
    }

    // ---------- C11: traslado ----------

    private static (TrasladoMaterialService Sut, List<Material> Materiales, List<StockMovement> Movs) Traslado(
        params Material[] materiales)
    {
        var lista = materiales.ToList();
        var repo = new Mock<IMaterialRepository>();
        repo.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .Returns(() => Task.FromResult<IReadOnlyList<Material>>(lista.ToList()));
        foreach (var m in materiales)
            repo.Setup(r => r.GetByIdAsync(m.Id, It.IsAny<CancellationToken>())).ReturnsAsync(m);
        repo.Setup(r => r.AddAsync(It.IsAny<Material>(), It.IsAny<CancellationToken>()))
            .Callback<Material, CancellationToken>((m, _) => lista.Add(m))
            .Returns(Task.CompletedTask);
        var plantas = new Mock<IPlantaInventarioRepository>();
        plantas.Setup(p => p.GetByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantaInventario { Id = 2, Nombre = "Planta 2", Activo = true });
        var movs = new List<StockMovement>();
        var stock = new Mock<IStockMovementRepository>();
        stock.Setup(s => s.AddRangeAsync(It.IsAny<IEnumerable<StockMovement>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<StockMovement>, CancellationToken>((rows, _) => movs.AddRange(rows))
            .Returns(Task.CompletedTask);
        var sut = new TrasladoMaterialService(
            repo.Object, plantas.Object, stock.Object, new InsumoCostoService(), new Mock<IUnitOfWork>().Object);
        return (sut, lista, movs);
    }

    [Fact]
    public async Task Trasladar_AMaterialExistente_MueveStockYPromediaElCosto()
    {
        var origen = new Material
        {
            Id = 1, Code = "mat1", CodigoAlmacen = "T-01", Name = "Tela", Unit = MaterialUnit.Metros,
            PlantaInventarioId = 1, Stock = 50, CostoPromedioPonderado = 10
        };
        var destino = new Material
        {
            Id = 2, Code = "mat2", CodigoAlmacen = "T-01", Name = "Tela azul", Unit = MaterialUnit.Metros,
            PlantaInventarioId = 2, Stock = 10, CostoPromedioPonderado = 16
        };
        var (sut, lista, movs) = Traslado(origen, destino);

        var result = await sut.TrasladarAsync(new TrasladoMaterialDto(1, 2, 20), 1, UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.Equal(30, origen.Stock);
        Assert.Equal(30, destino.Stock);
        Assert.Equal(12m, destino.CostoPromedioPonderado); // (10×16 + 20×10) / 30
        Assert.Equal(2, lista.Count);
        Assert.Equal(StockMovementType.TrasladoSalida, movs[0].TipoMovimiento);
        Assert.Equal(StockMovementType.TrasladoEntrada, movs[1].TipoMovimiento);
        Assert.All(movs, m => Assert.Equal(10m, m.CostoUnitario));
        Assert.False(result.Value!.MaterialCreadoEnDestino);
    }

    [Fact]
    public async Task Trasladar_SinMaterialEnDestino_LoCreaConElMismoCosto()
    {
        var origen = new Material
        {
            Id = 1, Code = "mat1", Name = "Botón", Unit = MaterialUnit.Unidades,
            PlantaInventarioId = 1, Stock = 100, CostoPromedioPonderado = 300, StockSinCosto = 30
        };
        var (sut, lista, _) = Traslado(origen);

        var result = await sut.TrasladarAsync(new TrasladoMaterialDto(1, 2, 50), 1, UserRoles.Administrador);

        Assert.True(result.Success, result.Message);
        Assert.True(result.Value!.MaterialCreadoEnDestino);
        var creado = Assert.Single(lista, m => m.PlantaInventarioId == 2);
        Assert.Equal(50, creado.Stock);
        Assert.Equal(30, creado.StockSinCosto); // las 30 sin costo viajan primero y siguen sin costo
        Assert.Equal(300m, creado.CostoPromedioPonderado);
        Assert.Equal(50, origen.Stock);
        Assert.Equal(0, origen.StockSinCosto);
        Assert.NotEqual(origen.Code, creado.Code);
    }

    [Fact]
    public async Task Trasladar_MasDelStock_OPorNoAdministrador_Falla()
    {
        var origen = new Material { Id = 1, Code = "mat1", Name = "Hilo", PlantaInventarioId = 1, Stock = 5 };
        var (sut, _, movs) = Traslado(origen);

        var deMas = await sut.TrasladarAsync(new TrasladoMaterialDto(1, 2, 6), 1, UserRoles.Administrador);
        var bodega = await sut.TrasladarAsync(new TrasladoMaterialDto(1, 2, 1), 3, UserRoles.EncargadoDeBodega);
        var mismaPlanta = await sut.TrasladarAsync(new TrasladoMaterialDto(1, 1, 1), 1, UserRoles.Administrador);

        Assert.False(deMas.Success);
        Assert.False(bodega.Success);
        Assert.False(mismaPlanta.Success);
        Assert.Equal(5, origen.Stock);
        Assert.Empty(movs);
    }
}
