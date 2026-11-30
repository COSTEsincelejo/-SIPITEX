using Moq;
using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Tests;

/// <summary>
/// Inicio "Mis pendientes": a quién le toca cada orden y qué tarjetas ve cada rol.
/// </summary>
public class MisPendientesTests
{
    private static List<ProductionOrderStage> Etapas(int trazo, int confeccion, int calidad, int terminado) =>
    [
        new() { Id = 1, Name = "Trazo", SortOrder = 1, QuantityReceived = trazo },
        new() { Id = 2, Name = "Confección", SortOrder = 2, QuantityReceived = confeccion },
        new() { Id = 3, Name = "Control de Calidad", SortOrder = 3, QuantityReceived = calidad },
        new() { Id = 4, Name = "Terminado", SortOrder = 4, QuantityReceived = terminado }
    ];

    [Fact]
    public void PasoOrden_Pendiente_LeTocaAlAdministrador()
    {
        var e = PasoOrden.Calcular(OrderStatus.Pendiente, OrderMaterialsStatus.NoAplica, [], 0);
        Assert.Equal(2, e.Paso);
        Assert.Equal(UserRoles.Administrador, e.LeTocaARol);
    }

    [Fact]
    public void PasoOrden_SinMaterialEntregado_LeTocaALaBodega()
    {
        var e = PasoOrden.Calcular(OrderStatus.EnProceso, OrderMaterialsStatus.PendienteRevisionPlantaInventario, Etapas(20, 0, 0, 0), 0);
        Assert.Equal(3, e.Paso);
        Assert.Equal(UserRoles.EncargadoDeBodega, e.LeTocaARol);
    }

    [Fact]
    public void PasoOrden_ConUnidadesEnEtapas_LeTocaAlInstructor()
    {
        var e = PasoOrden.Calcular(OrderStatus.EnProceso, OrderMaterialsStatus.ListaParaProduccion, Etapas(0, 12, 6, 2), 0);
        Assert.Equal(4, e.Paso);
        Assert.Equal(UserRoles.Instructor, e.LeTocaARol);
        Assert.Equal(12, e.EnProduccion);
        Assert.Equal(6, e.EnCalidad);
        Assert.Equal(2, e.EnTerminado);
    }

    [Fact]
    public void PasoOrden_SoloQuedaTerminado_LeTocaALaBodegaRecibir()
    {
        var e = PasoOrden.Calcular(OrderStatus.EnProceso, OrderMaterialsStatus.ListaParaProduccion, Etapas(0, 0, 0, 5), 0);
        Assert.Equal(6, e.Paso);
        Assert.Equal(UserRoles.EncargadoDeBodega, e.LeTocaARol);
    }

    [Fact]
    public void PasoOrden_FinalizadaConPrendasEnBodega_TocaDespachar()
    {
        Assert.Equal(7, PasoOrden.Calcular(OrderStatus.Finalizada, OrderMaterialsStatus.ListaParaProduccion, [], 4).Paso);
        Assert.Equal(PasoOrden.Terminada, PasoOrden.Calcular(OrderStatus.Finalizada, OrderMaterialsStatus.ListaParaProduccion, [], 0).Paso);
    }

    // ---- Servicio ----

    private readonly Mock<IProductionOrderService> _orders = new();
    private readonly Mock<IProductionFlowRepository> _flow = new();
    private readonly Mock<IDespachoService> _despachos = new();
    private readonly Mock<ISolicitudMaterialService> _solicitudes = new();
    private readonly Mock<IMaterialRepository> _materiales = new();

    private static ProductionOrderDto Orden(int id, OrderStatus status, OrderMaterialsStatus mat) =>
        new(id, $"OP-{id:000}", "Camisa", 20, 0, 0, status, new DateOnly(2026, 12, 12), "", mat);

    private PendientesService CrearSut(params (ProductionOrderDto Orden, List<ProductionOrderStage> Etapas, int PorDespachar)[] datos)
    {
        _orders.Setup(o => o.GetOrdersAsync(It.IsAny<int?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(datos.Select(d => d.Orden).ToList());
        foreach (var d in datos)
        {
            _flow.Setup(f => f.GetStagesByOrderAsync(d.Orden.Id, It.IsAny<CancellationToken>())).ReturnsAsync(d.Etapas);
            _despachos.Setup(s => s.GetResumenAsync(d.Orden.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new DespachoResumenDto(d.PorDespachar, 0, d.PorDespachar));
        }
        _materiales.Setup(m => m.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<Material>
        {
            new Material { Id = 1, Name = "Tela", Stock = 0, MinStock = 5, PlantaInventarioId = 1 },
            new Material { Id = 2, Name = "Hilo", Stock = 0, MinStock = 5, PlantaInventarioId = 2 },
            new Material { Id = 3, Name = "Botón", Stock = 50, MinStock = 5, PlantaInventarioId = 1 }
        });
        _solicitudes.Setup(s => s.GetListForPlantaInventarioAsync(It.IsAny<IReadOnlyList<int>?>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<SolicitudMaterialListItemDto>());
        return new PendientesService(_orders.Object, _flow.Object, _despachos.Object, _solicitudes.Object, _materiales.Object);
    }

    [Fact]
    public async Task Bodega_VeEntregasRecepcionesYDespachos_YCriticosSoloDeSusPlantas()
    {
        var sut = CrearSut(
            (Orden(1, OrderStatus.EnProceso, OrderMaterialsStatus.PendienteRevisionPlantaInventario), Etapas(20, 0, 0, 0), 0),
            (Orden(2, OrderStatus.EnProceso, OrderMaterialsStatus.ListaParaProduccion), Etapas(0, 0, 0, 3), 0),
            (Orden(3, OrderStatus.Finalizada, OrderMaterialsStatus.ListaParaProduccion), Etapas(0, 0, 0, 0), 9));

        var r = await sut.GetAsync(8, UserRoles.EncargadoDeBodega, "Bodega", [1], false);

        Assert.Contains(r.Tarjetas, t => t.Numero == "OP-001" && t.Controlador == "PlantasInventarioOrdenes");
        Assert.Contains(r.Tarjetas, t => t.Numero == "3" && t.Titulo.Contains("para recibir"));
        Assert.Contains(r.Tarjetas, t => t.Numero == "9" && t.Titulo.Contains("por despachar"));
        Assert.Contains(r.Tarjetas, t => t.Numero == "1" && t.Titulo.Contains("crítico"));
        Assert.All(r.Tarjetas, t => Assert.False(t.EsEspera));
        Assert.Equal(4, r.TotalAcciones);
        Assert.DoesNotContain(r.Tarjetas, t => t.Controlador is "Calidad" or "Fichas");
    }

    [Fact]
    public async Task Instructor_VeLoQueLeTocaYEsperaLoDeOtros()
    {
        var sut = CrearSut(
            (Orden(1, OrderStatus.EnProceso, OrderMaterialsStatus.ListaParaProduccion), Etapas(0, 12, 6, 0), 0),
            (Orden(2, OrderStatus.EnProceso, OrderMaterialsStatus.PendienteRevisionPlantaInventario), Etapas(20, 0, 0, 0), 0),
            (Orden(3, OrderStatus.Pendiente, OrderMaterialsStatus.NoAplica), [], 0));

        var r = await sut.GetAsync(5, UserRoles.Instructor, "Instructor", null, puedeAprobarOrdenes: false);

        Assert.Contains(r.Tarjetas, t => t.Numero == "OP-001" && t.Boton == "Ir a producir" && t.Metodo == "Detail");
        var calidad = Assert.Single(r.Tarjetas, t => t.Controlador == "Calidad");
        Assert.Equal("6", calidad.Numero);
        Assert.Equal("1", calidad.Ruta!["orderId"]);
        Assert.Contains(r.Tarjetas, t => t.EsEspera && t.EsperaA == UserRoles.EncargadoDeBodega);
        Assert.Contains(r.Tarjetas, t => t.EsEspera && t.EsperaA == UserRoles.Administrador);
        Assert.Equal(2, r.TotalAcciones);
        Assert.True(r.Ordenes.First().EsTuya);
    }

    [Fact]
    public async Task InstructorConPermiso_PuedeAprobarDesdeElInicio()
    {
        var sut = CrearSut((Orden(3, OrderStatus.Pendiente, OrderMaterialsStatus.NoAplica), [], 0));

        var r = await sut.GetAsync(5, UserRoles.Instructor, "Instructor", null, puedeAprobarOrdenes: true);

        var t = Assert.Single(r.Tarjetas);
        Assert.False(t.EsEspera);
        Assert.Equal("Revisar y aprobar", t.Boton);
    }

    [Fact]
    public async Task Administrador_VeAprobacionesYCriticosDeTodasLasPlantas()
    {
        var sut = CrearSut(
            (Orden(1, OrderStatus.Pendiente, OrderMaterialsStatus.NoAplica), [], 0),
            (Orden(2, OrderStatus.Pendiente, OrderMaterialsStatus.NoAplica), [], 0));

        var r = await sut.GetAsync(1, UserRoles.Administrador, "Admin", null, true);

        Assert.Contains(r.Tarjetas, t => t.Numero == "2" && t.Titulo.Contains("aprobación") && t.Metodo == "Index");
        Assert.Contains(r.Tarjetas, t => t.Numero == "2" && t.Titulo.Contains("crítico"));
    }

    [Fact]
    public async Task SinNadaPendiente_DevuelveListaVacia()
    {
        var sut = CrearSut();
        _materiales.Setup(m => m.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new List<Material>());

        var r = await sut.GetAsync(5, UserRoles.Instructor, "Instructor", null, false);

        Assert.Empty(r.Tarjetas);
        Assert.Empty(r.Ordenes);
        Assert.Equal(0, r.TotalAcciones);
    }
}
