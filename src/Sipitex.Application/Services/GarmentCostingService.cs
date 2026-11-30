using Microsoft.Extensions.Logging;
using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;

namespace Sipitex.Application.Services;

// Costo oficial = solo materiales congelados al consumo (costo de la entrega o de la solicitud).
// Por prenda = Σ (cantidad × CostoUnitarioAlMomento) / unidades recibidas en bodega
//              (mientras no haya unidades recibidas, se estima sobre la meta de la orden).
// Mano de obra: solo referencia (horas de grupos × tarifa). No entra en el total oficial.
public class GarmentCostingService : IGarmentCostingService
{
    public const string AvisoCostoIncompleto = "costo incompleto";

    private readonly IConsumoMaterialRepository _consumos;
    private readonly IGrupoConfeccionRepository _grupos;
    private readonly IProductionOrderRepository _orders;
    private readonly ICostingSettingsService _costingSettings;
    private readonly ILogger<GarmentCostingService> _logger;
    private readonly IProductionOrderBomSnapshotRepository? _fichas;

    public GarmentCostingService(
        IConsumoMaterialRepository consumos,
        IGrupoConfeccionRepository grupos,
        IProductionOrderRepository orders,
        ICostingSettingsService costingSettings,
        ILogger<GarmentCostingService> logger,
        IProductionOrderBomSnapshotRepository? fichas = null)
    {
        _consumos = consumos;
        _grupos = grupos;
        _orders = orders;
        _costingSettings = costingSettings;
        _logger = logger;
        _fichas = fichas;
    }

    public async Task<GarmentCostDto> CalcularAsync(
        int productionOrderId,
        CancellationToken cancellationToken = default)
    {
        var tarifa = await _costingSettings.GetLaborHourRateAsync(cancellationToken);
        var tarifaOk = tarifa > 0;

        var order = await _orders.GetByIdAsync(productionOrderId, cancellationToken);
        if (order is null)
            return Empty(productionOrderId, tarifa, tarifaOk);

        var consumos = await _consumos.GetByOrderIdAsync(productionOrderId, cancellationToken);
        decimal materialesOrden = 0;
        foreach (var consumo in consumos)
            materialesOrden += consumo.Cantidad * consumo.CostoUnitarioAlMomento;
        materialesOrden = decimal.Round(materialesOrden, 4, MidpointRounding.AwayFromZero);

        var volumen = Math.Max(0, order.TotalQuantity);
        var recibidas = Math.Max(0, order.ProducedQuantity);
        var sobreMeta = recibidas == 0;
        var divisor = sobreMeta ? volumen : recibidas;
        var costoPorUnidad = divisor > 0
            ? decimal.Round(materialesOrden / divisor, 4, MidpointRounding.AwayFromZero)
            : 0m;
        var costoFinal = materialesOrden;

        var grupos = await _grupos.GetByOrderIdAsync(productionOrderId, cancellationToken);
        var horas = decimal.Round(grupos.Sum(Horas), 4, MidpointRounding.AwayFromZero);
        var manoObraReferencia = tarifaOk
            ? decimal.Round(horas * tarifa, 2, MidpointRounding.AwayFromZero)
            : 0m;
        var incompleto = await CostoIncompletoAsync(productionOrderId, consumos, cancellationToken);

        var dto = new GarmentCostDto(
            order.Id,
            order.OrderNumber,
            volumen,
            costoPorUnidad,
            costoFinal,
            horas,
            tarifa,
            0,
            costoFinal,
            Formula(),
            tarifaOk,
            incompleto,
            recibidas,
            sobreMeta,
            manoObraReferencia,
            costoFinal + manoObraReferencia);

        _logger.LogInformation(
            "Costeo de orden {OrderId} ({OrderNumber}): volumen={Volumen}, materiales/ud={Unitario}, total={Total} (mano de obra excluida)",
            order.Id, order.OrderNumber, dto.Volumen, dto.CostoMaterialesPorUnidad, dto.Total);

        return dto;
    }

    public static string Formula() =>
        "costo por prenda = Σ (cantidad consumida × costo unitario de la entrega) / unidades recibidas en bodega (o la meta si aún no hay). Mano de obra: solo referencia, no incluida.";

    private static GarmentCostDto Empty(int productionOrderId, decimal tarifa, bool tarifaOk) =>
        new(productionOrderId, string.Empty, 0, 0, 0, 0, tarifa, 0, 0, Formula(), tarifaOk);

    private async Task<bool> CostoIncompletoAsync(
        int productionOrderId,
        IReadOnlyList<Domain.Entities.ConsumoMaterial> consumos,
        CancellationToken cancellationToken)
    {
        if (consumos.Any(c => c.Cantidad > 0 && c.CostoUnitarioAlMomento <= 0))
            return true;
        if (_fichas is null)
            return false;

        var ficha = await _fichas.GetByOrderIdAsync(productionOrderId, cancellationToken);
        return ficha.Any(l =>
            l.QuantityPerUnit > 0
            && (l.Material is null || l.Material.CostoPromedioPonderado <= 0));
    }

    private static decimal Horas(Domain.Entities.GrupoConfeccion g)
    {
        if (g.HoraFin is not TimeOnly fin)
            return 0;
        var span = fin - g.HoraInicio;
        if (span < TimeSpan.Zero)
            span += TimeSpan.FromHours(24);
        return (decimal)span.TotalHours;
    }
}
