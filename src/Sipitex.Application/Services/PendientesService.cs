using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

// Inicio "Mis pendientes": cuenta lo que le toca a cada rol a partir del estado real de las órdenes.
public class PendientesService : IPendientesService
{
    private const int MaxOrdenesEnCurso = 8;
    private const int MaxFinalizadasRevisadas = 30;

    private readonly IProductionOrderService _orders;
    private readonly IProductionFlowRepository _flow;
    private readonly IDespachoService _despachos;
    private readonly ISolicitudMaterialService _solicitudes;
    private readonly IMaterialRepository _materiales;

    public PendientesService(
        IProductionOrderService orders,
        IProductionFlowRepository flow,
        IDespachoService despachos,
        ISolicitudMaterialService solicitudes,
        IMaterialRepository materiales)
    {
        _orders = orders;
        _flow = flow;
        _despachos = despachos;
        _solicitudes = solicitudes;
        _materiales = materiales;
    }

    public async Task<MisPendientesDto> GetAsync(
        int? userId,
        string? role,
        string? name,
        IReadOnlyList<int>? plantaIds,
        bool puedeAprobarOrdenes,
        CancellationToken cancellationToken = default)
    {
        var ordenes = await _orders.GetOrdersAsync(userId, role, name, cancellationToken);

        // Solo las vivas y las finalizadas recientes (pueden tener prendas por despachar).
        var candidatas = ordenes
            .Where(o => o.Status is OrderStatus.Pendiente or OrderStatus.EnProceso)
            .Concat(ordenes.Where(o => o.Status == OrderStatus.Finalizada)
                .OrderByDescending(o => o.Id)
                .Take(MaxFinalizadasRevisadas))
            .ToList();

        var estados = new List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)>();
        foreach (var o in candidatas)
        {
            IReadOnlyList<ProductionOrderStage> etapas = o.Status == OrderStatus.Pendiente
                ? []
                : (await _flow.GetStagesByOrderAsync(o.Id, cancellationToken)) ?? [];
            var porDespachar = o.Status == OrderStatus.Pendiente
                ? 0
                : (await _despachos.GetResumenAsync(o.Id, cancellationToken)).Disponibles;
            estados.Add((o, PasoOrden.Calcular(o.Status, o.MaterialsStatus, etapas, porDespachar)));
        }

        var tarjetas = role switch
        {
            UserRoles.Administrador => await TarjetasAdministradorAsync(estados, cancellationToken),
            UserRoles.EncargadoDeBodega => await TarjetasBodegaAsync(estados, plantaIds, cancellationToken),
            UserRoles.Instructor => TarjetasInstructor(estados, puedeAprobarOrdenes),
            _ => new List<PendienteDto>()
        };

        var enCurso = estados
            .Where(e => e.Estado.Paso is >= 1 and <= 7)
            .OrderByDescending(e => e.Estado.LeTocaARol == role)
            .ThenBy(e => e.Orden.Deadline)
            .Take(MaxOrdenesEnCurso)
            .Select(e => new OrdenEnCursoDto(
                e.Orden.Id, e.Orden.OrderNumber, e.Orden.ProductName,
                e.Estado.Paso, e.Estado.NombrePaso, e.Estado.LeTocaARol,
                e.Estado.LeTocaARol == role))
            .ToList();

        return new MisPendientesDto(tarjetas, enCurso);
    }

    private async Task<List<PendienteDto>> TarjetasAdministradorAsync(
        List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)> estados,
        CancellationToken cancellationToken)
    {
        var tarjetas = new List<PendienteDto>();

        var porAprobar = estados.Where(e => e.Orden.Status == OrderStatus.Pendiente).ToList();
        if (porAprobar.Count > 0)
            tarjetas.Add(Accion(porAprobar, Plural(porAprobar.Count, "orden espera", "órdenes esperan") + " tu aprobación",
                "Al aprobar, el sistema carga los materiales de la receta y la orden pasa a la bodega.",
                "Revisar y aprobar"));

        var criticos = await ContarCriticosAsync(null, cancellationToken);
        if (criticos > 0)
            tarjetas.Add(new PendienteDto(criticos.ToString(), Plural(criticos, "material", "materiales") + " en nivel crítico",
                "Tienen stock mínimo definido y no quedan existencias.",
                "Ver inventario", "PlantasInventario", "Index", new Dictionary<string, string> { ["nivel"] = "Critico" }));

        var sinMaterial = estados.Where(e => e.Estado.Paso == 3).ToList();
        if (sinMaterial.Count > 0)
            tarjetas.Add(Espera(sinMaterial.Count, Plural(sinMaterial.Count, "orden aprobada espera", "órdenes aprobadas esperan") + " material",
                "No pueden producir hasta que la bodega entregue.", UserRoles.EncargadoDeBodega));

        var porRecibir = estados.Sum(e => e.Estado.EnTerminado);
        if (porRecibir > 0)
            tarjetas.Add(Espera(porRecibir, Plural(porRecibir, "unidad terminada", "unidades terminadas") + " sin recibir",
                "Ya pasaron calidad. Cuentan para la meta cuando la bodega las recibe.", UserRoles.EncargadoDeBodega));

        return tarjetas;
    }

    private async Task<List<PendienteDto>> TarjetasBodegaAsync(
        List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)> estados,
        IReadOnlyList<int>? plantaIds,
        CancellationToken cancellationToken)
    {
        var tarjetas = new List<PendienteDto>();

        var sinMaterial = estados.Where(e => e.Estado.Paso == 3).ToList();
        if (sinMaterial.Count > 0)
            tarjetas.Add(sinMaterial.Count == 1
                ? new PendienteDto(sinMaterial[0].Orden.OrderNumber, "espera material",
                    "Está aprobada. Sin tu entrega no puede empezar a producir.",
                    "Entregar material", "PlantasInventarioOrdenes", "Detail", Id(sinMaterial[0].Orden.Id))
                : new PendienteDto(sinMaterial.Count.ToString(), "órdenes esperan material",
                    "Están aprobadas. Sin tu entrega no pueden empezar a producir.",
                    "Entregar material", "PlantasInventarioOrdenes", "Index"));

        var conTerminado = estados.Where(e => e.Estado.EnTerminado > 0).ToList();
        var porRecibir = conTerminado.Sum(e => e.Estado.EnTerminado);
        if (porRecibir > 0)
            tarjetas.Add(Accion(conTerminado, porRecibir, Plural(porRecibir, "unidad lista", "unidades listas") + " para recibir",
                "Ya pasaron calidad. Recíbelas para que cuenten en la meta.", "Recibir en bodega"));

        if (plantaIds is { Count: > 0 })
        {
            var solicitudes = (await _solicitudes.GetListForPlantaInventarioAsync(plantaIds, true, cancellationToken)).Count;
            if (solicitudes > 0)
                tarjetas.Add(new PendienteDto(solicitudes.ToString(), Plural(solicitudes, "solicitud", "solicitudes") + " por revisar",
                    "Pedidos de instructores. Elige el material exacto y la cantidad.",
                    "Revisar solicitudes", "PlantasInventarioSolicitudes", "Index"));
        }

        var conDespacho = estados.Where(e => e.Estado.PorDespachar > 0).ToList();
        var porDespachar = conDespacho.Sum(e => e.Estado.PorDespachar);
        if (porDespachar > 0)
            tarjetas.Add(Accion(conDespacho, porDespachar, Plural(porDespachar, "prenda", "prendas") + " por despachar",
                "Están recibidas en bodega. Registra el cliente o destino al despacharlas.", "Despachar"));

        if (plantaIds is { Count: > 0 })
        {
            var criticos = await ContarCriticosAsync(plantaIds, cancellationToken);
            if (criticos > 0)
                tarjetas.Add(new PendienteDto(criticos.ToString(), Plural(criticos, "material", "materiales") + " en nivel crítico",
                    "En tus plantas: tienen mínimo definido y no quedan existencias.",
                    "Ver inventario", "PlantasInventario", "Index", new Dictionary<string, string> { ["nivel"] = "Critico" }));
        }

        return tarjetas;
    }

    private static List<PendienteDto> TarjetasInstructor(
        List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)> estados,
        bool puedeAprobarOrdenes)
    {
        var tarjetas = new List<PendienteDto>();

        var listas = estados.Where(e => e.Estado.Paso == 4 && e.Estado.EnProduccion > 0).ToList();
        if (listas.Count == 1)
            tarjetas.Add(new PendienteDto(listas[0].Orden.OrderNumber, "lista para producir",
                $"La bodega ya entregó el material. {listas[0].Estado.EnProduccion} unidades esperan en las etapas.",
                "Ir a producir", "Ordenes", "Detail", Id(listas[0].Orden.Id)));
        else if (listas.Count > 1)
            tarjetas.Add(new PendienteDto(listas.Count.ToString(), "órdenes listas para producir",
                "La bodega ya entregó el material. Procesa y envía las unidades por etapas.",
                "Ver mis órdenes", "Ordenes", "Index"));

        var conCalidad = estados.Where(e => e.Estado.EnCalidad > 0).ToList();
        var enCalidad = conCalidad.Sum(e => e.Estado.EnCalidad);
        if (enCalidad > 0)
            tarjetas.Add(new PendienteDto(enCalidad.ToString(), Plural(enCalidad, "unidad espera", "unidades esperan") + " calidad",
                "Decide para cada grupo: aprobada, reproceso o rechazada.",
                "Inspeccionar", "Calidad", "Index",
                conCalidad.Count == 1 ? new Dictionary<string, string> { ["orderId"] = conCalidad[0].Orden.Id.ToString() } : null));

        var porAprobar = estados.Where(e => e.Orden.Status == OrderStatus.Pendiente).ToList();
        if (porAprobar.Count > 0)
            tarjetas.Add(puedeAprobarOrdenes
                ? Accion(porAprobar, Plural(porAprobar.Count, "orden espera", "órdenes esperan") + " tu aprobación",
                    "Tienes permiso para aprobar. Al aprobar se cargan los materiales de la receta.", "Revisar y aprobar")
                : Espera(porAprobar.Count, Plural(porAprobar.Count, "orden sin aprobar", "órdenes sin aprobar"),
                    "Todavía no se pueden producir.", UserRoles.Administrador));

        var sinMaterial = estados.Where(e => e.Estado.Paso == 3).ToList();
        if (sinMaterial.Count > 0)
            tarjetas.Add(Espera(sinMaterial.Count, Plural(sinMaterial.Count, "orden sin material", "órdenes sin material") + " todavía",
                "No puedes producir hasta que la bodega entregue.", UserRoles.EncargadoDeBodega));

        return tarjetas;
    }

    private async Task<int> ContarCriticosAsync(IReadOnlyList<int>? plantaIds, CancellationToken cancellationToken)
    {
        var materiales = (await _materiales.GetAllAsync(cancellationToken)) ?? [];
        return materiales
            .Where(m => plantaIds is null || plantaIds.Contains(m.PlantaInventarioId))
            .Count(m => StockNivelHelper.Classify(m.Stock, m.MinStock) == StockNivel.Critico);
    }

    // Una sola orden → su detalle; varias → la lista de órdenes.
    private static PendienteDto Accion(
        List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)> ordenes, string titulo, string detalle, string boton) =>
        Accion(ordenes, ordenes.Count, titulo, detalle, boton);

    private static PendienteDto Accion(
        List<(ProductionOrderDto Orden, EstadoFlujoOrden Estado)> ordenes, int numero, string titulo, string detalle, string boton) =>
        ordenes.Count == 1
            ? new PendienteDto(numero.ToString(), titulo, $"{ordenes[0].Orden.OrderNumber} · {detalle}", boton, "Ordenes", "Detail", Id(ordenes[0].Orden.Id))
            : new PendienteDto(numero.ToString(), titulo, detalle, boton, "Ordenes", "Index");

    private static PendienteDto Espera(int numero, string titulo, string detalle, string rol) =>
        new(numero.ToString(), titulo, detalle, EsEspera: true, EsperaA: rol);

    private static Dictionary<string, string> Id(int id) => new() { ["id"] = id.ToString() };

    private static string Plural(int n, string uno, string varios) => n == 1 ? uno : varios;
}
