using Sipitex.Application.DTOs;

namespace Sipitex.Application.Interfaces.Services;

public interface IPendientesService
{
    /// <param name="plantaIds">Plantas del Encargado de bodega; null = todas (Administrador).</param>
    /// <param name="puedeAprobarOrdenes">El visor tiene permiso para aprobar órdenes (Admin o Instructor con Ordenes.Aprobar).</param>
    Task<MisPendientesDto> GetAsync(
        int? userId,
        string? role,
        string? name,
        IReadOnlyList<int>? plantaIds,
        bool puedeAprobarOrdenes,
        CancellationToken cancellationToken = default);
}
