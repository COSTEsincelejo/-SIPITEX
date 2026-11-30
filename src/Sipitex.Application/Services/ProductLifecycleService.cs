using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

public class ProductLifecycleService : IProductLifecycleService
{
    private readonly IProductStateMachine _machine;
    private readonly IProductionOrderRepository _orders;
    private readonly IPrendaTrazableRepository _prendas;
    private readonly IProductionFlowRepository _flow;
    private readonly IActivityLogService _activityLog;
    private readonly IUnitOfWork _unitOfWork;

    public ProductLifecycleService(
        IProductStateMachine machine,
        IProductionOrderRepository orders,
        IPrendaTrazableRepository prendas,
        IProductionFlowRepository flow,
        IActivityLogService activityLog,
        IUnitOfWork unitOfWork)
    {
        _machine = machine;
        _orders = orders;
        _prendas = prendas;
        _flow = flow;
        _activityLog = activityLog;
        _unitOfWork = unitOfWork;
    }

    public async Task<ServiceResult> TransitionAsync(
        int productionOrderId,
        EstadoProducto to,
        int actorUserId,
        string? justificacion = null,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(productionOrderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden de producción no encontrada.");

        var from = order.EstadoProducto;
        var hasJustificacion = !string.IsNullOrWhiteSpace(justificacion);
        if (!_machine.CanTransition(from, to, hasJustificacion, out var error))
            return ServiceResult.Fail(error ?? "Transición no permitida.");

        order.EstadoProducto = to;
        _orders.Update(order);
        await CopyToPrendasAsync(order.Id, to, cancellationToken);

        var fromIdx = Array.IndexOf(ProductStateMachine.Sequence, from);
        var toIdx = Array.IndexOf(ProductStateMachine.Sequence, to);
        if (toIdx >= 0 && fromIdx >= 0 && toIdx < fromIdx)
            await MoveCurrentStageToAsync(order, to, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (actorUserId > 0)
        {
            await _activityLog.LogAsync(
                actorUserId,
                ActivityLogActions.ChangeProductState,
                ActivityLogEntities.ProductionOrder,
                entityId: order.Id.ToString(),
                details: $"{from}→{to}" + (hasJustificacion ? $"; {justificacion!.Trim()}" : string.Empty),
                cancellationToken);
        }

        return ServiceResult.Ok($"Estado del producto en {order.OrderNumber}: {from} → {to}.");
    }

    public async Task AlignWithStageAsync(
        ProductionOrder order,
        string? stageName,
        CancellationToken cancellationToken = default)
    {
        // EstadoProducto no tiene Cancelado. La cancelación vive en OrderStatus.
        if (order.Status == OrderStatus.Cancelada)
            return;
        if (!EstadoProductoEtapa.TryForStage(stageName, out var target))
            return;

        if (order.EstadoProducto != target)
        {
            order.EstadoProducto = target;
            _orders.Update(order);
        }

        await SincronizarPrendasAsync(order, cancellationToken);
    }

    // C7: cada prenda toma el estado de la etapa donde está su unidad.
    // Las prendas se ordenan por código; las primeras ocupan las posiciones más avanzadas:
    // primero lo recibido como producto terminado, luego el WIP de la última etapa hacia la primera.
    // Las prendas que no caben en ninguna posición (merma retirada) conservan su último estado.
    // Sin unidades en ninguna etapa (flujo operado sin cantidades) se copia el estado de la orden.
    public async Task SincronizarPrendasAsync(
        ProductionOrder order,
        CancellationToken cancellationToken = default)
    {
        if (order.Status == OrderStatus.Cancelada)
            return;

        var todas = await _prendas.GetByOrderForUpdateAsync(order.Id, cancellationToken) ?? [];
        // C10: las prendas despachadas (Venta / entrega) ya salieron; no se reubican.
        var despachadas = todas.Count(p => p.Estado == EstadoProducto.VentaEntrega);
        var prendas = todas
            .Where(p => p.Estado != EstadoProducto.VentaEntrega)
            .OrderBy(p => p.Codigo, StringComparer.Ordinal)
            .ThenBy(p => p.Id)
            .ToList();
        if (prendas.Count == 0)
            return;

        var posiciones = new List<(EstadoProducto Estado, int Unidades)>();
        var terminadasEnBodega = order.ProducedQuantity - despachadas;
        if (terminadasEnBodega > 0)
            posiciones.Add((EstadoProducto.ProductoTerminado, terminadasEnBodega));

        var etapas = await _flow.GetStagesByOrderAsync(order.Id, cancellationToken) ?? [];
        foreach (var etapa in etapas.OrderByDescending(e => e.SortOrder))
        {
            if (etapa.QuantityAvailable > 0 && EstadoProductoEtapa.TryForStage(etapa.Name, out var estado))
                posiciones.Add((estado, etapa.QuantityAvailable));
        }

        if (posiciones.Sum(p => p.Unidades) == 0)
        {
            foreach (var prenda in prendas)
                prenda.Estado = order.EstadoProducto;
            return;
        }

        var i = 0;
        foreach (var (estado, unidades) in posiciones)
        {
            for (var k = 0; k < unidades && i < prendas.Count; k++, i++)
                prendas[i].Estado = estado;
        }
    }

    private async Task CopyToPrendasAsync(
        int productionOrderId,
        EstadoProducto target,
        CancellationToken cancellationToken)
    {
        var prendas = await _prendas.GetByOrderForUpdateAsync(productionOrderId, cancellationToken);
        foreach (var prenda in prendas)
        {
            if (prenda.Estado != target)
                prenda.Estado = target;
        }
    }

    // Un retroceso del ciclo (calidad Malo → Confección) deja la etapa actual en el mismo punto.
    private async Task MoveCurrentStageToAsync(
        ProductionOrder order,
        EstadoProducto target,
        CancellationToken cancellationToken)
    {
        var stages = await _flow.GetStagesByOrderAsync(order.Id, cancellationToken);
        var stage = stages
            .OrderBy(s => s.SortOrder)
            .FirstOrDefault(s => EstadoProductoEtapa.TryForStage(s.Name, out var mapped) && mapped == target);
        if (stage is null)
            return;

        if (stage.Status == ProductionStageStatus.Finalizado)
        {
            stage.Status = ProductionStageStatus.EnProceso;
            stage.CompletedAtUtc = null;
            _flow.UpdateStage(stage);
        }

        if (order.CurrentStageId == stage.Id)
            return;

        order.CurrentStageId = stage.Id;
        _orders.Update(order);
    }
}
