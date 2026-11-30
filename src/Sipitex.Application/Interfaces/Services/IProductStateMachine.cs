using Sipitex.Application.DTOs;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Interfaces.Services;

public interface IProductStateMachine
{
    bool CanTransition(EstadoProducto from, EstadoProducto to, bool justificacionRetroceso, out string? error);
    IReadOnlyList<EstadoProducto> AllowedTransitions(EstadoProducto from, bool allowBackward);
}

public interface IProductLifecycleService
{
    Task<ServiceResult> TransitionAsync(
        int productionOrderId,
        EstadoProducto to,
        int actorUserId,
        string? justificacion = null,
        CancellationToken cancellationToken = default);

    // Alinea el ciclo de la orden y de sus prendas con la etapa en la que está el taller.
    // No guarda: el llamador persiste en la misma operación del avance.
    Task AlignWithStageAsync(
        ProductionOrder order,
        string? stageName,
        CancellationToken cancellationToken = default);

    // C7: reparte el estado de las prendas según dónde están las unidades
    // (producto terminado recibido y WIP de cada etapa). No guarda.
    Task SincronizarPrendasAsync(
        ProductionOrder order,
        CancellationToken cancellationToken = default);
}
