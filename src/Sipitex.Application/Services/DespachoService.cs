using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

// C10: la bodega despacha (venta o entrega) producto terminado ya recibido de una orden.
// Resta el inventario de producto terminado, deja un movimiento negativo y lleva
// esas prendas a «Venta / entrega».
public class DespachoService : IDespachoService
{
    private readonly IProductionOrderRepository _orders;
    private readonly IProductionFlowRepository _flow;
    private readonly IPrendaTrazableRepository _prendas;
    private readonly IUnitOfWork _uow;

    public DespachoService(
        IProductionOrderRepository orders,
        IProductionFlowRepository flow,
        IPrendaTrazableRepository prendas,
        IUnitOfWork uow)
    {
        _orders = orders;
        _flow = flow;
        _prendas = prendas;
        _uow = uow;
    }

    public async Task<DespachoResumenDto> GetResumenAsync(int productionOrderId, CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(productionOrderId, cancellationToken);
        if (order is null)
            return new DespachoResumenDto(0, 0, 0);
        var despachadas = await DespachadasAsync(productionOrderId, cancellationToken);
        var recibidas = Math.Max(0, order.ProducedQuantity);
        return new DespachoResumenDto(recibidas, despachadas, Math.Max(0, recibidas - despachadas));
    }

    public async Task<ServiceResult> DespacharAsync(
        DespachoDto dto,
        int actorUserId,
        string actorName,
        string actorRole,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(actorRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(actorRole, UserRoles.EncargadoDeBodega, StringComparison.OrdinalIgnoreCase))
            return ServiceResult.Fail("El despacho lo hace el Encargado de bodega o el Administrador.");
        if (dto.Cantidad <= 0)
            return ServiceResult.Fail("La cantidad a despachar debe ser mayor que cero.");
        var destino = (dto.Destino ?? string.Empty).Trim();
        if (destino.Length == 0)
            return ServiceResult.Fail("Indique a quién o a dónde se despacha.");

        var order = await _orders.GetByIdAsync(dto.ProductionOrderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");
        if (order.Status == OrderStatus.Cancelada)
            return ServiceResult.Fail("La orden está cancelada.");

        var despachadas = await DespachadasAsync(order.Id, cancellationToken);
        var disponibles = Math.Max(0, order.ProducedQuantity - despachadas);
        if (dto.Cantidad > disponibles)
            return ServiceResult.Fail(
                $"De {order.OrderNumber} hay {disponibles} prendas recibidas en bodega sin despachar.");

        var stock = await _flow.GetFinishedGoodAsync(order.ProductName, cancellationToken);
        if (stock is null || stock.Stock < dto.Cantidad)
            return ServiceResult.Fail(
                $"El inventario de producto terminado de «{order.ProductName}» no alcanza ({stock?.Stock ?? 0:0.##} uds).");

        stock.Stock -= dto.Cantidad;
        _flow.UpdateFinishedGood(stock);

        var observaciones = string.IsNullOrWhiteSpace(dto.Observaciones)
            ? $"Despacho a {destino}"
            : $"Despacho a {destino}. {dto.Observaciones.Trim()}";
        await _flow.AddFinishedGoodMovementAsync(new FinishedGoodMovement
        {
            ProductName = order.ProductName,
            Quantity = -dto.Cantidad,
            ProductionOrderId = order.Id,
            ActorUserId = actorUserId,
            Observations = Trunc(observaciones, 500)
        }, cancellationToken);

        // Las primeras prendas (por código) que están como producto terminado pasan a Venta / entrega.
        var prendas = (await _prendas.GetByOrderForUpdateAsync(order.Id, cancellationToken) ?? [])
            .Where(p => p.Estado == EstadoProducto.ProductoTerminado)
            .OrderBy(p => p.Codigo, StringComparer.Ordinal)
            .ThenBy(p => p.Id)
            .Take(dto.Cantidad);
        foreach (var prenda in prendas)
            prenda.Estado = EstadoProducto.VentaEntrega;

        await _flow.AddHistoryAsync(new ProductionOrderHistoryEntry
        {
            ProductionOrderId = order.Id,
            EventType = ProductionHistoryEventType.Note,
            Message = $"Despacho: {dto.Cantidad} {order.ProductName} — {observaciones}.",
            ActorUserId = actorUserId,
            ActorUserName = actorName,
            Quantity = dto.Cantidad
        }, cancellationToken);

        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"Despachadas {dto.Cantidad} prendas de {order.OrderNumber} a {destino}.");
    }

    private async Task<int> DespachadasAsync(int orderId, CancellationToken cancellationToken)
    {
        var movimientos = await _flow.GetFinishedGoodMovementsByOrderAsync(orderId, cancellationToken) ?? [];
        return (int)movimientos.Where(m => m.Quantity < 0).Sum(m => -m.Quantity);
    }

    private static string Trunc(string value, int max) => value.Length <= max ? value : value[..max];
}
