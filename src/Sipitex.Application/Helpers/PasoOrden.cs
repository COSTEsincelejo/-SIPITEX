using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Helpers;

/// <summary>
/// En qué paso del flujo oficial va una orden y a qué rol le toca moverla.
/// Pasos: 1 Creada · 2 Aprobada · 3 Material entregado · 4 Producción · 5 Calidad · 6 Recibida · 7 Despachada.
/// <see cref="EstadoFlujoOrden.Paso"/> es el paso que falta hacer (8 = orden terminada; 0 = cancelada).
/// </summary>
public static class PasoOrden
{
    public const int Terminada = 8;

    public static readonly IReadOnlyList<string> Nombres =
    [
        "Creada", "Aprobada", "Material entregado", "Producción", "Calidad", "Recibida", "Despachada"
    ];

    /// <summary>Misma regla a partir de las etapas del detalle MES (DTO).</summary>
    public static EstadoFlujoOrden CalcularDesdeDetalle(
        OrderStatus status,
        OrderMaterialsStatus materiales,
        IEnumerable<DTOs.OrderStageDto>? etapas,
        int porDespachar) =>
        Calcular(status, materiales,
            (etapas ?? []).Select(s => new ProductionOrderStage
            {
                Id = s.Id,
                Name = s.Name,
                SortOrder = s.SortOrder,
                QuantityReceived = s.QuantityAvailable
            }).ToList(),
            porDespachar);

    public static EstadoFlujoOrden Calcular(
        OrderStatus status,
        OrderMaterialsStatus materiales,
        IReadOnlyList<ProductionOrderStage>? etapas,
        int porDespachar)
    {
        var ordenadas = (etapas ?? []).OrderBy(s => s.SortOrder).ToList();
        var ultima = ordenadas.LastOrDefault();
        var enCalidad = ordenadas.Where(ProductionFlowService.EsEtapaDeCalidad).Sum(s => s.QuantityAvailable);
        var enTerminado = ultima is null || ProductionFlowService.EsEtapaDeCalidad(ultima) ? 0 : ultima.QuantityAvailable;
        var enProduccion = ordenadas
            .Where(s => s != ultima && !ProductionFlowService.EsEtapaDeCalidad(s))
            .Sum(s => s.QuantityAvailable);

        EstadoFlujoOrden Estado(int paso, string nombre, string? rol) =>
            new(paso, nombre, rol, enProduccion, enCalidad, enTerminado, Math.Max(0, porDespachar));

        switch (status)
        {
            case OrderStatus.Cancelada:
                return Estado(0, "Cancelada", null);
            case OrderStatus.Pendiente:
                return Estado(2, "Aprobar orden", UserRoles.Administrador);
            case OrderStatus.Finalizada:
                return porDespachar > 0
                    ? Estado(7, "Despachar", UserRoles.EncargadoDeBodega)
                    : Estado(Terminada, "Terminada", null);
        }

        // En proceso
        if (materiales is not (OrderMaterialsStatus.NoAplica or OrderMaterialsStatus.ListaParaProduccion))
            return Estado(3, "Entregar material", UserRoles.EncargadoDeBodega);
        if (enProduccion > 0)
            return Estado(4, "Producción", UserRoles.Instructor);
        if (enCalidad > 0)
            return Estado(5, "Control de calidad", UserRoles.Instructor);
        if (enTerminado > 0)
            return Estado(6, "Recibir en bodega", UserRoles.EncargadoDeBodega);
        return Estado(4, "Producción", UserRoles.Instructor);
    }
}

/// <param name="Paso">Paso que falta hacer (1–7), 8 si terminó, 0 si se canceló.</param>
/// <param name="LeTocaARol">Rol que debe actuar (constantes de <see cref="UserRoles"/>); null si nadie.</param>
public record EstadoFlujoOrden(
    int Paso,
    string NombrePaso,
    string? LeTocaARol,
    int EnProduccion,
    int EnCalidad,
    int EnTerminado,
    int PorDespachar);
