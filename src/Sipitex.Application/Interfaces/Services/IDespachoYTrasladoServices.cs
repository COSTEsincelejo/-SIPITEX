using Sipitex.Application.DTOs;

namespace Sipitex.Application.Interfaces.Services;

// C10: despacho (venta o entrega) de producto terminado recibido en bodega.
public interface IDespachoService
{
    Task<DespachoResumenDto> GetResumenAsync(int productionOrderId, CancellationToken cancellationToken = default);

    Task<ServiceResult> DespacharAsync(
        DespachoDto dto,
        int actorUserId,
        string actorName,
        string actorRole,
        CancellationToken cancellationToken = default);
}

// C11: traslado real de un material de una planta de inventario a otra.
public interface ITrasladoMaterialService
{
    Task<ServiceResult<TrasladoResultadoDto>> TrasladarAsync(
        TrasladoMaterialDto dto,
        int actorUserId,
        string actorRole,
        CancellationToken cancellationToken = default);
}
