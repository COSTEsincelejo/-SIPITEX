using System.Globalization;
using Microsoft.Extensions.Logging;
using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

// Flujo MES aditivo: no altera consumo BOM ni materiales de planta de inventario
public class ProductionFlowService : IProductionFlowService
{
    public static readonly string[] DefaultStageNames =
        ["Trazo", "Corte", "Confección", "Control de Calidad", "Terminado"];

    private readonly IProductionOrderRepository _orders;
    private readonly IProductionFlowRepository _flow;
    private readonly IOrderMaterialRequirementRepository _materials;
    private readonly IProductionOrderBomSnapshotRepository _snapshots;
    private readonly IBomRepository _boms;
    private readonly IUserRepository _users;
    private readonly IMaterialRepository _materialRepository;
    private readonly IStockMovementRepository _stockMovements;
    private readonly IUnitOfWork _uow;
    private readonly IProductLifecycleService _lifecycle;
    private readonly ILogger<ProductionFlowService> _logger;
    private readonly IConsumoMaterialRepository? _consumos;

    public ProductionFlowService(
        IProductionOrderRepository orders,
        IProductionFlowRepository flow,
        IOrderMaterialRequirementRepository materials,
        IProductionOrderBomSnapshotRepository snapshots,
        IBomRepository boms,
        IUserRepository users,
        IMaterialRepository materialRepository,
        IStockMovementRepository stockMovements,
        IUnitOfWork uow,
        IProductLifecycleService lifecycle,
        ILogger<ProductionFlowService> logger,
        IConsumoMaterialRepository? consumos = null)
    {
        _orders = orders;
        _flow = flow;
        _materials = materials;
        _snapshots = snapshots;
        _boms = boms;
        _users = users;
        _materialRepository = materialRepository;
        _stockMovements = stockMovements;
        _uow = uow;
        _lifecycle = lifecycle;
        _logger = logger;
        _consumos = consumos;
    }

    public async Task EnsureDefaultTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _flow.GetAllTemplatesAsync(cancellationToken);
        if (existing.Count > 0) return;

        foreach (var product in new[] { "Camisa", "Pantalón", "*" })
        {
            var template = new ProductFlowTemplate
            {
                ProductName = product,
                Name = product == "*" ? "Flujo genérico SIPITEX" : $"Flujo {product}",
                IsActive = true,
                Stages = DefaultStageNames.Select((n, i) => new ProductFlowStageTemplate
                {
                    Name = n,
                    SortOrder = i + 1,
                    IsOptional = false
                }).ToList()
            };
            await _flow.AddTemplateAsync(template, cancellationToken);
        }

        await _uow.SaveChangesAsync(cancellationToken);
    }

    public async Task EnsureStagesForOrderAsync(
        int orderId,
        string? actorName = null,
        CancellationToken cancellationToken = default)
    {
        await EnsureDefaultTemplatesAsync(cancellationToken);

        var order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null || order.Status == OrderStatus.Cancelada) return;

        var stages = await _flow.GetStagesByOrderAsync(orderId, cancellationToken);
        if (stages.Count > 0) return;

        var template = await _flow.GetActiveTemplateByProductAsync(order.ProductName, cancellationToken)
                       ?? await _flow.GetActiveTemplateByProductAsync("*", cancellationToken);

        var defs = template?.Stages.OrderBy(s => s.SortOrder).ToList()
                   ?? DefaultStageNames.Select((n, i) => new ProductFlowStageTemplate
                   {
                       Name = n,
                       SortOrder = i + 1
                   }).ToList();

        var created = defs.Select(d => new ProductionOrderStage
        {
            ProductionOrderId = orderId,
            Name = d.Name,
            SortOrder = d.SortOrder,
            IsOptional = d.IsOptional,
            Status = ProductionStageStatus.Pendiente,
            QuantityReceived = d.SortOrder == 1 ? order.TotalQuantity : 0
        }).ToList();

        await _flow.AddStagesAsync(created, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        // Recargar para Ids
        stages = await _flow.GetStagesByOrderAsync(orderId, cancellationToken);
        var first = stages.OrderBy(s => s.SortOrder).FirstOrDefault();
        if (first is not null)
        {
            order.CurrentStageId = first.Id;
            await _lifecycle.AlignWithStageAsync(order, first.Name, cancellationToken);
            _orders.Update(order);
        }

        await _flow.AddHistoryAsync(new ProductionOrderHistoryEntry
        {
            ProductionOrderId = orderId,
            EventType = ProductionHistoryEventType.OrderCreated,
            Message = $"Flujo inicializado con {stages.Count} etapas.",
            ActorUserName = actorName
        }, cancellationToken);

        await _uow.SaveChangesAsync(cancellationToken);
    }

    public async Task<OrderMesDetailDto?> GetMesDetailAsync(
        int orderId,
        int? actorUserId,
        string? actorRole,
        CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return null;

        await EnsureStagesForOrderAsync(orderId, cancellationToken: cancellationToken);
        order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return null;

        var stages = await _flow.GetStagesByOrderAsync(orderId, cancellationToken);
        var history = await _flow.GetHistoryByOrderAsync(orderId, cancellationToken);
        var movements = await _flow.GetMovementsByOrderAsync(orderId, cancellationToken);
        var fgMoves = await _flow.GetFinishedGoodMovementsByOrderAsync(orderId, cancellationToken);
        var matLines = await _materials.GetByOrderIdAsync(orderId, cancellationToken);
        var fg = await _flow.GetFinishedGoodAsync(order.ProductName, cancellationToken);

        var qtyPct = order.TotalQuantity > 0
            ? Math.Min(100, (int)Math.Round(order.ProducedQuantity * 100m / order.TotalQuantity))
            : 0;
        var flowPct = ComputeFlowPercent(stages);
        var combined = (qtyPct + flowPct) / 2;

        var currentName = stages.FirstOrDefault(s => s.Id == order.CurrentStageId)?.Name
                          ?? stages.FirstOrDefault(s => s.Status != ProductionStageStatus.Finalizado)?.Name;

        var canManage = string.Equals(actorRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase)
                        && order.Status == OrderStatus.EnProceso;

        var mrp = await BuildMrpHintAsync(order, cancellationToken);

        return new OrderMesDetailDto(
            order.Id,
            order.OrderNumber,
            order.ProductName,
            order.ClientName,
            order.Status,
            order.MaterialsStatus,
            order.TotalQuantity,
            order.ProducedQuantity,
            qtyPct,
            flowPct,
            combined,
            currentName,
            order.Deadline,
            mrp,
            fg?.Stock ?? 0,
            canManage,
            stages.Select(s => new OrderStageDto(
                s.Id, s.Name, s.SortOrder, s.IsOptional, s.Status,
                s.InstructorUserId, s.InstructorUser?.Nombre,
                s.StartedAtUtc, s.CompletedAtUtc, s.Observations,
                s.QuantityReceived, s.QuantityProcessed, s.QuantitySent, s.QuantityWithdrawn,
                s.QuantityAvailable,
                s.Id == order.CurrentStageId)).ToList(),
            matLines.Select(MapMaterialLine).ToList(),
            history.Select(h => new OrderHistoryDto(
                h.Id, h.AtUtc, h.EventType, h.Message, h.ActorUserName, h.StageName, h.Quantity)).ToList(),
            movements.Select(m => new OrderStageMovementDto(
                m.Id, m.MovementType, m.Quantity, m.AtUtc,
                m.ActorUser?.Nombre ?? $"#{m.ActorUserId}",
                m.FromStage?.Name, m.ToStage?.Name, m.Motive, m.Observations)).ToList(),
            fgMoves.Select(f => new FinishedGoodMovementDto(
                f.Id, f.ProductName, f.Quantity, f.AtUtc,
                f.ActorUser?.Nombre ?? $"#{f.ActorUserId}", f.Observations)).ToList());
    }

    public async Task<ServiceResult> AddStageAsync(
        AddOrderStageDto dto, int actorUserId, string actorName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult.Fail("Nombre de etapa obligatorio.");

        var order = await _orders.GetByIdAsync(dto.OrderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");
        var closed = RejectIfOrderClosed(order);
        if (closed is not null) return closed;
        var stages = await _flow.GetStagesByOrderAsync(dto.OrderId, cancellationToken);
        var nextOrder = stages.Count == 0 ? 1 : stages.Max(s => s.SortOrder) + 1;

        await _flow.AddStageAsync(new ProductionOrderStage
        {
            ProductionOrderId = dto.OrderId,
            Name = dto.Name.Trim(),
            SortOrder = nextOrder,
            IsOptional = dto.IsOptional,
            Status = ProductionStageStatus.Pendiente
        }, cancellationToken);

        await AddHistory(dto.OrderId, ProductionHistoryEventType.StageAdded,
            $"Etapa «{dto.Name.Trim()}» agregada.", actorUserId, actorName, null, null, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok("Etapa agregada.");
    }

    public async Task<ServiceResult> RemoveStageAsync(
        int stageId, int actorUserId, string actorName, CancellationToken cancellationToken = default)
    {
        var closed = await EnsureOrderNotClosedByStageAsync(stageId, cancellationToken);
        if (closed is not null) return closed;

        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        if (stage.QuantitySent > 0 || stage.QuantityProcessed > 0 || stage.QuantityWithdrawn > 0)
            return ServiceResult.Fail("No se puede eliminar una etapa con movimientos registrados.");
        var order = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        var name = stage.Name;
        _flow.RemoveStage(stage);

        if (order?.CurrentStageId == stageId)
        {
            order.CurrentStageId = null;
            _orders.Update(order);
        }

        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.StageRemoved,
            $"Etapa «{name}» eliminada.", actorUserId, actorName, null, null, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok("Etapa eliminada.");
    }

    public async Task<ServiceResult> MoveStageAsync(
        int stageId, int direction, int actorUserId, string actorName, CancellationToken cancellationToken = default)
    {
        var closed = await EnsureOrderNotClosedByStageAsync(stageId, cancellationToken);
        if (closed is not null) return closed;

        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");

        var stages = (await _flow.GetStagesByOrderAsync(stage.ProductionOrderId, cancellationToken))
            .OrderBy(s => s.SortOrder).ToList();
        var idx = stages.FindIndex(s => s.Id == stageId);
        var swapIdx = idx + (direction < 0 ? -1 : 1);
        if (idx < 0 || swapIdx < 0 || swapIdx >= stages.Count)
            return ServiceResult.Fail("No se puede reordenar en esa dirección.");

        (stages[idx].SortOrder, stages[swapIdx].SortOrder) = (stages[swapIdx].SortOrder, stages[idx].SortOrder);
        _flow.UpdateStage(stages[idx]);
        _flow.UpdateStage(stages[swapIdx]);

        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.StageReordered,
            $"Etapas reordenadas: «{stages[idx].Name}» ↔ «{stages[swapIdx].Name}».",
            actorUserId, actorName, null, null, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok("Orden de etapas actualizado.");
    }

    public Task<ServiceResult> StartStageAsync(int stageId, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default) =>
        ChangeStageStatusAsync(stageId, ProductionStageStatus.EnProceso, actorUserId, actorName, actorRole,
            ProductionHistoryEventType.StageStarted, "iniciada", cancellationToken);

    public Task<ServiceResult> PauseStageAsync(int stageId, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default) =>
        ChangeStageStatusAsync(stageId, ProductionStageStatus.Pausado, actorUserId, actorName, actorRole,
            ProductionHistoryEventType.StagePaused, "pausada", cancellationToken);

    public Task<ServiceResult> ResumeStageAsync(int stageId, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default) =>
        ChangeStageStatusAsync(stageId, ProductionStageStatus.EnProceso, actorUserId, actorName, actorRole,
            ProductionHistoryEventType.StageResumed, "reanudada", cancellationToken);

    public async Task<ServiceResult> CompleteStageAsync(
        int stageId, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default)
    {
        var gate = await EnsureCanActOnStageAsync(stageId, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");

        stage.Status = ProductionStageStatus.Finalizado;
        stage.CompletedAtUtc = DateTime.UtcNow;
        _flow.UpdateStage(stage);

        var order = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        var stages = await _flow.GetStagesByOrderAsync(stage.ProductionOrderId, cancellationToken);
        var next = stages.Where(s => s.SortOrder > stage.SortOrder)
            .OrderBy(s => s.SortOrder).FirstOrDefault();

        if (order is not null)
        {
            order.CurrentStageId = next?.Id ?? stage.Id;
            await _lifecycle.AlignWithStageAsync(order, next?.Name ?? stage.Name, cancellationToken);
            _orders.Update(order);
        }

        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.StageCompleted,
            $"Etapa «{stage.Name}» finalizada." + (next is null ? "" : $" Siguiente: «{next.Name}»."),
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Etapa {StageId} «{StageName}» de orden {OrderId} finalizada por usuario {ActorUserId}",
            stage.Id, stage.Name, stage.ProductionOrderId, actorUserId);
        return ServiceResult.Ok(next is null
            ? "Etapa finalizada. No hay más etapas en el flujo."
            : $"Etapa finalizada. Flujo en «{next.Name}».");
    }

    public async Task<ServiceResult> AssignInstructorAsync(
        AssignStageInstructorDto dto, int actorUserId, string actorName, CancellationToken cancellationToken = default)
    {
        var stage = await _flow.GetStageByIdAsync(dto.StageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        var closed = await EnsureOrderNotClosedByStageAsync(dto.StageId, cancellationToken);
        if (closed is not null) return closed;
        if (dto.InstructorUserId is int uid)
        {
            var user = await _users.GetByIdAsync(uid, cancellationToken);
            if (user is null || user.Rol != UserRoles.Instructor)
                return ServiceResult.Fail("Seleccione un instructor válido.");
            stage.InstructorUserId = uid;
        }
        else
        {
            stage.InstructorUserId = null;
        }

        _flow.UpdateStage(stage);
        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.InstructorAssigned,
            dto.InstructorUserId is null
                ? $"Instructor desasignado de «{stage.Name}»."
                : $"Instructor asignado a «{stage.Name}».",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok("Instructor actualizado.");
    }

    public async Task<ServiceResult> ProcessUnitsAsync(
        ProcessStageUnitsDto dto, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default)
    {
        if (dto.Quantity <= 0) return ServiceResult.Fail("Cantidad inválida.");
        var gate = await EnsureCanActOnStageAsync(dto.StageId, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        var stage = await _flow.GetStageByIdAsync(dto.StageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        if (dto.Quantity > stage.QuantityAvailable)
            return ServiceResult.Fail($"Solo hay {stage.QuantityAvailable} unidades disponibles en la etapa.");

        stage.QuantityProcessed += dto.Quantity;
        if (stage.Status == ProductionStageStatus.Pendiente)
        {
            stage.Status = ProductionStageStatus.EnProceso;
            stage.StartedAtUtc ??= DateTime.UtcNow;
        }

        if (!string.IsNullOrWhiteSpace(dto.Observations))
            stage.Observations = dto.Observations.Trim();

        _flow.UpdateStage(stage);
        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.Note,
            $"Procesadas {dto.Quantity} uds en «{stage.Name}».",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken, dto.Quantity);
        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"Se registraron {dto.Quantity} unidades procesadas.");
    }

    public Task<ServiceResult> SendToNextAsync(
        SendToNextStageDto dto, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default) =>
        SendToNextCoreAsync(dto, actorUserId, actorName, actorRole, desdeInspeccion: false, cancellationToken);

    // desdeInspeccion: solo ApplyQualityResultAsync puede sacar unidades de la etapa de calidad (C8).
    private async Task<ServiceResult> SendToNextCoreAsync(
        SendToNextStageDto dto, int actorUserId, string actorName, string actorRole, bool desdeInspeccion,
        CancellationToken cancellationToken)
    {
        if (dto.Quantity <= 0) return ServiceResult.Fail("Cantidad inválida.");
        var gate = await EnsureCanActOnStageAsync(dto.FromStageId, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        var from = await _flow.GetStageByIdAsync(dto.FromStageId, cancellationToken);
        if (from is null) return ServiceResult.Fail("Etapa origen no encontrada.");
        if (!desdeInspeccion && EsEtapaDeCalidad(from))
            return ServiceResult.Fail(
                "Las unidades salen de Control de Calidad solo con una inspección (módulo Control de calidad).");
        if (dto.Quantity > from.QuantityAvailable)
            return ServiceResult.Fail($"Solo hay {from.QuantityAvailable} unidades disponibles para enviar.");

        var stages = await _flow.GetStagesByOrderAsync(from.ProductionOrderId, cancellationToken);
        var next = stages.Where(s => s.SortOrder > from.SortOrder).OrderBy(s => s.SortOrder).FirstOrDefault();
        if (next is null)
            return ServiceResult.Fail("No hay etapa siguiente. Use ingreso a inventario o finalice el flujo.");

        from.QuantitySent += dto.Quantity;
        next.QuantityReceived += dto.Quantity;
        if (next.Status == ProductionStageStatus.Pendiente)
        {
            next.Status = ProductionStageStatus.EnProceso;
            next.StartedAtUtc ??= DateTime.UtcNow;
        }

        _flow.UpdateStage(from);
        _flow.UpdateStage(next);

        var order = await _orders.GetByIdAsync(from.ProductionOrderId, cancellationToken);
        if (order is not null)
        {
            order.CurrentStageId = next.Id;
            await _lifecycle.AlignWithStageAsync(order, next.Name, cancellationToken);
            _orders.Update(order);
        }

        await _flow.AddMovementAsync(new ProductionOrderStageMovement
        {
            ProductionOrderId = from.ProductionOrderId,
            FromStageId = from.Id,
            ToStageId = next.Id,
            MovementType = "Send",
            Quantity = dto.Quantity,
            ActorUserId = actorUserId,
            Observations = dto.Observations
        }, cancellationToken);

        await AddHistory(from.ProductionOrderId, ProductionHistoryEventType.StageSent,
            $"Enviadas {dto.Quantity} uds de «{from.Name}» a «{next.Name}».",
            actorUserId, actorName, from.Id, from.Name, cancellationToken, dto.Quantity);
        await AddHistory(from.ProductionOrderId, ProductionHistoryEventType.StageReceived,
            $"Recibidas {dto.Quantity} uds en «{next.Name}».",
            actorUserId, actorName, next.Id, next.Name, cancellationToken, dto.Quantity);

        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"Enviadas {dto.Quantity} unidades a «{next.Name}».");
    }

    // C2: el producto terminado lo RECIBE la bodega (Encargado de bodega o Administrador),
    // solo desde la última etapa del flujo y con los materiales de la orden entregados.
    public async Task<ServiceResult> PartialInventoryInAsync(
        PartialInventoryInDto dto, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default)
    {
        if (dto.Quantity <= 0) return ServiceResult.Fail("Cantidad inválida.");
        if (!IsWarehouseOrAdmin(actorRole))
            return ServiceResult.Fail("El producto terminado lo recibe el Encargado de bodega o el Administrador, desde la etapa Terminado con «Recibir en bodega».");

        var closed = await EnsureOrderNotClosedByStageAsync(dto.StageId, cancellationToken);
        if (closed is not null) return closed;
        var sinMateriales = await RejectIfMaterialsNotDeliveredAsync(dto.StageId, cancellationToken);
        if (sinMateriales is not null) return sinMateriales;

        var result = await ApplyFinishedGoodInventoryInAsync(
            dto.OrderId, dto.StageId, dto.Quantity, dto.Observations,
            actorUserId, actorName, cancellationToken);
        if (!result.Success) return result;

        await _uow.SaveChangesAsync(cancellationToken);
        return result;
    }

    // Gap #14: reingreso EncargadoDeBodega/Admin desde Trazo…Terminado (material → ledger; producto → PartialInventoryIn)
    public async Task<ServiceResult> RegisterStageReentryAsync(
        StageReentryDto dto,
        int actorUserId,
        string actorName,
        string actorRole,
        CancellationToken cancellationToken = default)
    {
        if (!IsWarehouseOrAdmin(actorRole))
            return ServiceResult.Fail("Solo Encargado de bodega o Administrador pueden registrar reingresos desde etapas.");

        if (dto.Quantity <= 0) return ServiceResult.Fail("Cantidad inválida.");

        var orderGate = await _orders.GetByIdAsync(dto.OrderId, cancellationToken);
        if (orderGate is null) return ServiceResult.Fail("Orden no encontrada.");

        // El reingreso no mueve la etapa actual, así que el ciclo de la prenda tampoco cambia.
        // EncargadoDeBodega/Admin: no exige permiso de instructor por etapa (gap #14)
        var stage = await _flow.GetStageByIdAsync(dto.StageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        if (stage.ProductionOrderId != dto.OrderId)
            return ServiceResult.Fail("La etapa no pertenece a la orden indicada.");
        if (!DefaultStageNames.Contains(stage.Name, StringComparer.OrdinalIgnoreCase))
            return ServiceResult.Fail("La etapa de origen debe ser Trazo, Corte, Confección, Control de Calidad o Terminado.");

        if (dto.MaterialId is int materialId)
        {
            var materialResult = await ApplyMaterialStageReentryAsync(
                dto.OrderId, stage, materialId, dto.Quantity, dto.Observations,
                actorUserId, actorName, cancellationToken);
            if (!materialResult.Success) return materialResult;
            try
            {
                await _uow.ExecuteInTransactionAsync(
                    ct => _uow.SaveChangesAsync(ct),
                    cancellationToken);
            }
            catch (ConflictoConcurrenciaStockException)
            {
                return ServiceResult.Fail(ConflictoConcurrenciaStockException.Mensaje);
            }

            return materialResult;
        }

        var closed = RejectIfOrderClosed(orderGate);
        if (closed is not null) return closed;

        if (dto.Quantity != decimal.Truncate(dto.Quantity) || dto.Quantity > int.MaxValue)
            return ServiceResult.Fail("El reingreso de producto terminado se registra en unidades enteras.");

        var fgResult = await ApplyFinishedGoodInventoryInAsync(
            dto.OrderId, dto.StageId, (int)dto.Quantity, dto.Observations,
            actorUserId, actorName, cancellationToken);
        if (!fgResult.Success) return fgResult;
        await _uow.SaveChangesAsync(cancellationToken);
        return fgResult;
    }

    public async Task<ServiceResult> PartialWithdrawAsync(
        PartialWithdrawalDto dto, int actorUserId, string actorName, string actorRole, CancellationToken cancellationToken = default)
    {
        if (dto.Quantity <= 0) return ServiceResult.Fail("Cantidad inválida.");
        if (string.IsNullOrWhiteSpace(dto.Motive))
            return ServiceResult.Fail("El motivo es obligatorio.");

        var gate = await EnsureCanActOnStageAsync(dto.StageId, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        var stage = await _flow.GetStageByIdAsync(dto.StageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        if (dto.Quantity > stage.QuantityAvailable)
            return ServiceResult.Fail($"Solo hay {stage.QuantityAvailable} unidades disponibles.");

        stage.QuantityWithdrawn += dto.Quantity;
        _flow.UpdateStage(stage);

        var ordenRetiro = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        if (ordenRetiro is not null)
            await _lifecycle.SincronizarPrendasAsync(ordenRetiro, cancellationToken);

        await _flow.AddMovementAsync(new ProductionOrderStageMovement
        {
            ProductionOrderId = stage.ProductionOrderId,
            FromStageId = stage.Id,
            MovementType = "Withdraw",
            Quantity = dto.Quantity,
            ActorUserId = actorUserId,
            AuthorizedByUserId = dto.AuthorizedByUserId,
            Motive = dto.Motive.Trim(),
            Observations = dto.Observations
        }, cancellationToken);

        await AddHistory(stage.ProductionOrderId, ProductionHistoryEventType.PartialWithdrawal,
            $"Salida parcial de «{stage.Name}»: {dto.Quantity} uds. Motivo: {dto.Motive.Trim()}.",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken, dto.Quantity);

        // Merma o retiro: esas unidades ya no llegarán a bodega. Si con eso lo recibido
        // ya cubre la meta efectiva, la orden se cierra aquí mismo.
        if (ordenRetiro is not null)
            await FinalizarSiCumpleMetaAsync(ordenRetiro, dto.Quantity, actorUserId, actorName, cancellationToken);

        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok("Salida parcial registrada y auditada.");
    }

    public async Task<ServiceResult> ApplyQualityResultAsync(
        int orderId,
        int units,
        QualityResult result,
        string? motivo,
        int actorUserId,
        string actorName,
        string actorRole,
        CancellationToken cancellationToken = default)
    {
        if (units <= 0) return ServiceResult.Fail("Cantidad inválida.");

        var order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");
        var closed = RejectIfOrderClosed(order);
        if (closed is not null) return closed;

        var etapas = (await _flow.GetStagesByOrderAsync(orderId, cancellationToken) ?? [])
            .OrderBy(s => s.SortOrder)
            .ToList();
        var calidad = etapas.FirstOrDefault(EsEtapaDeCalidad);
        if (calidad is null)
            return ServiceResult.Fail("La orden no tiene una etapa de Control de Calidad en su flujo.");

        var gate = await EnsureCanActOnStageAsync(calidad.Id, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        if (units > calidad.QuantityAvailable)
            return ServiceResult.Fail(
                $"En «{calidad.Name}» hay {calidad.QuantityAvailable} unidades por inspeccionar. Envíe primero las unidades a esa etapa.");

        var nota = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        switch (result)
        {
            case QualityResult.Aprobada:
                return await SendToNextCoreAsync(
                    new SendToNextStageDto(calidad.Id, units, nota ?? "Aprobadas en control de calidad"),
                    actorUserId, actorName, actorRole, desdeInspeccion: true, cancellationToken);

            case QualityResult.Rechazada:
                return await PartialWithdrawAsync(
                    new PartialWithdrawalDto(calidad.Id, units, nota ?? "Rechazadas en control de calidad (merma)", null, null),
                    actorUserId, actorName, actorRole, cancellationToken);

            case QualityResult.Reproceso:
                return await ReturnToConfeccionAsync(
                    order, etapas, calidad, units, nota ?? "Reproceso de calidad",
                    actorUserId, actorName, cancellationToken);

            default:
                return ServiceResult.Fail("Resultado de calidad no reconocido.");
        }
    }

    public static bool EsEtapaDeCalidad(ProductionOrderStage stage) =>
        EstadoProductoEtapa.TryForStage(stage.Name, out var e) && e == EstadoProducto.Calidad;

    // Reproceso: solo las unidades inspeccionadas vuelven a Confección (o a la etapa anterior a calidad).
    private async Task<ServiceResult> ReturnToConfeccionAsync(
        ProductionOrder order,
        IReadOnlyList<ProductionOrderStage> etapas,
        ProductionOrderStage calidad,
        int units,
        string motivo,
        int actorUserId,
        string actorName,
        CancellationToken cancellationToken)
    {
        var anteriores = etapas.Where(s => s.SortOrder < calidad.SortOrder).ToList();
        var destino = anteriores.LastOrDefault(s =>
                          EstadoProductoEtapa.TryForStage(s.Name, out var e) && e == EstadoProducto.Confeccion)
                      ?? anteriores.LastOrDefault();
        if (destino is null)
            return ServiceResult.Fail("No hay una etapa anterior a calidad para el reproceso.");

        calidad.QuantitySent += units;
        destino.QuantityReceived += units;
        if (destino.Status is ProductionStageStatus.Finalizado or ProductionStageStatus.Pendiente)
        {
            destino.Status = ProductionStageStatus.EnProceso;
            destino.StartedAtUtc ??= DateTime.UtcNow;
            destino.CompletedAtUtc = null;
        }

        _flow.UpdateStage(calidad);
        _flow.UpdateStage(destino);

        await _flow.AddMovementAsync(new ProductionOrderStageMovement
        {
            ProductionOrderId = order.Id,
            FromStageId = calidad.Id,
            ToStageId = destino.Id,
            MovementType = "Return",
            Quantity = units,
            ActorUserId = actorUserId,
            Motive = motivo
        }, cancellationToken);

        await _lifecycle.SincronizarPrendasAsync(order, cancellationToken);

        await AddHistory(order.Id, ProductionHistoryEventType.Note,
            $"Reproceso: {units} uds vuelven de «{calidad.Name}» a «{destino.Name}». Motivo: {motivo}.",
            actorUserId, actorName, calidad.Id, calidad.Name, cancellationToken, units);

        await _uow.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"{units} unidades vuelven a «{destino.Name}» para reproceso.");
    }

    public async Task<ServiceResult> SetStagePermissionAsync(
        UpsertStagePermissionDto dto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.StageName))
            return ServiceResult.Fail("Nombre de etapa obligatorio.");

        var existing = await _flow.GetPermissionAsync(dto.UserId, dto.StageName.Trim(), cancellationToken);
        if (dto.Allowed)
        {
            if (existing is null)
            {
                await _flow.AddPermissionAsync(new InstructorStagePermission
                {
                    UserId = dto.UserId,
                    StageName = dto.StageName.Trim()
                }, cancellationToken);
                await _uow.SaveChangesAsync(cancellationToken);
            }
            return ServiceResult.Ok("Permiso otorgado.");
        }

        if (existing is not null)
        {
            _flow.RemovePermission(existing);
            await _uow.SaveChangesAsync(cancellationToken);
        }

        return ServiceResult.Ok("Permiso revocado.");
    }

    public async Task LogProductionRegisteredAsync(
        int orderId, int units, string? actorName, CancellationToken cancellationToken = default)
    {
        await AddHistory(orderId, ProductionHistoryEventType.ProductionRegistered,
            $"Producción registrada: +{units} unidades.",
            null, actorName, null, null, cancellationToken, units);
        await _uow.SaveChangesAsync(cancellationToken);
    }

    private async Task<ServiceResult> ChangeStageStatusAsync(
        int stageId,
        ProductionStageStatus newStatus,
        int actorUserId,
        string actorName,
        string actorRole,
        ProductionHistoryEventType eventType,
        string verb,
        CancellationToken cancellationToken)
    {
        var gate = await EnsureCanActOnStageAsync(stageId, actorUserId, actorRole, cancellationToken);
        if (gate is not null) return gate;

        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");

        stage.Status = newStatus;
        if (newStatus == ProductionStageStatus.EnProceso)
            stage.StartedAtUtc ??= DateTime.UtcNow;
        _flow.UpdateStage(stage);

        var order = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        if (order is not null && newStatus == ProductionStageStatus.EnProceso)
        {
            order.CurrentStageId = stage.Id;
            await _lifecycle.AlignWithStageAsync(order, stage.Name, cancellationToken);
            _orders.Update(order);
        }

        await AddHistory(stage.ProductionOrderId, eventType,
            $"Etapa «{stage.Name}» {verb}.",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Etapa {StageId} «{StageName}» de orden {OrderId} {Verb} por usuario {ActorUserId}",
            stage.Id, stage.Name, stage.ProductionOrderId, verb, actorUserId);
        return ServiceResult.Ok($"Etapa {verb}.");
    }

    private async Task<ServiceResult?> EnsureOrderNotClosedByStageAsync(
        int stageId, CancellationToken cancellationToken)
    {
        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        var order = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");
        return RejectIfOrderClosed(order);
    }

    /// <summary>
    /// Meta efectiva = cantidad total − unidades que salieron del flujo como merma o retiro
    /// (movimientos "Withdraw"). La orden se finaliza cuando lo recibido en bodega la cubre.
    /// <paramref name="unidadesPerdidasNuevas"/> suma un retiro registrado en esta misma operación
    /// que todavía no está guardado.
    /// </summary>
    private async Task FinalizarSiCumpleMetaAsync(
        ProductionOrder order,
        int unidadesPerdidasNuevas,
        int actorUserId,
        string actorName,
        CancellationToken cancellationToken)
    {
        if (order.Status != OrderStatus.EnProceso)
            return;

        var movimientos = await _flow.GetMovementsByOrderAsync(order.Id, cancellationToken) ?? [];
        var perdidas = movimientos
            .Where(m => string.Equals(m.MovementType, "Withdraw", StringComparison.Ordinal))
            .Sum(m => m.Quantity) + unidadesPerdidasNuevas;
        var metaEfectiva = Math.Max(0, order.TotalQuantity - perdidas);

        if (order.ProducedQuantity < metaEfectiva)
            return;

        order.Status = OrderStatus.Finalizada;
        _orders.Update(order);

        _logger.LogInformation(
            "Orden cambió de estado. OrdenId {OrdenId} Numero {OrderNumber} EstadoAnterior {EstadoAnterior} EstadoNuevo {EstadoNuevo} UsuarioId {UsuarioId}",
            order.Id,
            order.OrderNumber,
            OrderStatus.EnProceso,
            order.Status,
            actorUserId);

        var detalle = perdidas > 0
            ? $"Orden finalizada: {order.ProducedQuantity} recibidas de {order.TotalQuantity} ({perdidas} por merma o retiro)."
            : $"Orden finalizada: {order.ProducedQuantity} recibidas de {order.TotalQuantity}.";
        await AddHistory(order.Id, ProductionHistoryEventType.Note, detalle,
            actorUserId, actorName, null, null, cancellationToken, order.ProducedQuantity);
    }

    private async Task<ServiceResult?> RejectIfMaterialsNotDeliveredAsync(
        int stageId, CancellationToken cancellationToken)
    {
        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        var order = await _orders.GetByIdAsync(stage.ProductionOrderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");
        if (OrderMaterialService.CanRegisterProduction(order))
            return null;
        return ServiceResult.Fail(
            "No se puede operar el MES: la bodega todavía no ha entregado todos los materiales de la orden. Le toca al Encargado de bodega en «Entregar material a órdenes».");
    }

    private static ServiceResult? RejectIfOrderClosed(ProductionOrder order)
    {
        if (order.Status == OrderStatus.Pendiente)
            return ServiceResult.Fail(
                "La orden está pendiente de aprobación y no admite operaciones MES. La aprueba el Administrador (o un Instructor con permiso para aprobar) con «Aprobar orden» en el detalle.");
        if (order.Status == OrderStatus.Cancelada)
            return ServiceResult.Fail("La orden está cancelada y no admite más operaciones. El material sobrante se devuelve en «Devolver sobrantes».");
        if (order.Status == OrderStatus.Finalizada)
            return ServiceResult.Fail("La orden está finalizada y no admite más operaciones. El material sobrante se devuelve en «Devolver sobrantes».");
        return null;
    }

    private async Task<ServiceResult?> EnsureCanActOnStageAsync(
        int stageId, int actorUserId, string actorRole, CancellationToken cancellationToken)
    {
        var closed = await EnsureOrderNotClosedByStageAsync(stageId, cancellationToken);
        if (closed is not null) return closed;

        // Misma regla que «Registrar producción»: sin entrega completa de bodega no se opera el MES.
        var sinMateriales = await RejectIfMaterialsNotDeliveredAsync(stageId, cancellationToken);
        if (sinMateriales is not null) return sinMateriales;

        if (string.Equals(actorRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase))
            return null;

        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");

        if (stage.InstructorUserId is int assigned && assigned == actorUserId)
            return null;

        if (await _flow.HasStagePermissionAsync(actorUserId, stage.Name, cancellationToken))
            return null;

        return ServiceResult.Fail($"Sin permiso para operar la etapa «{stage.Name}».");
    }

    private static bool IsWarehouseOrAdmin(string actorRole) =>
        string.Equals(actorRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase)
        || string.Equals(actorRole, UserRoles.EncargadoDeBodega, StringComparison.OrdinalIgnoreCase);

    // Núcleo compartido con PartialInventoryIn (producto terminado) — sin SaveChanges
    private async Task<ServiceResult> ApplyFinishedGoodInventoryInAsync(
        int orderId,
        int stageId,
        int quantity,
        string? observations,
        int actorUserId,
        string actorName,
        CancellationToken cancellationToken)
    {
        var stage = await _flow.GetStageByIdAsync(stageId, cancellationToken);
        if (stage is null) return ServiceResult.Fail("Etapa no encontrada.");
        if (quantity > stage.QuantityAvailable)
            return ServiceResult.Fail($"Solo hay {stage.QuantityAvailable} unidades disponibles.");

        var order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");
        if (stage.ProductionOrderId != order.Id)
            return ServiceResult.Fail("La etapa no pertenece a la orden indicada.");

        // C2: solo entra a producto terminado lo que llegó a la última etapa (después de calidad).
        var etapas = await _flow.GetStagesByOrderAsync(order.Id, cancellationToken) ?? [];
        var ultima = etapas.OrderBy(s => s.SortOrder).LastOrDefault();
        if (ultima is null || ultima.Id != stage.Id)
            return ServiceResult.Fail(ultima is null
                ? "La orden no tiene etapas; no se puede recibir producto terminado."
                : $"El producto terminado solo se recibe desde la última etapa («{ultima.Name}»).");

        stage.QuantityWithdrawn += quantity; // sale del WIP de la etapa hacia inventario terminado
        _flow.UpdateStage(stage);

        var fg = await _flow.GetFinishedGoodAsync(order.ProductName, cancellationToken);
        if (fg is null)
        {
            fg = new FinishedGoodStock { ProductName = order.ProductName, Stock = quantity };
            await _flow.AddFinishedGoodAsync(fg, cancellationToken);
        }
        else
        {
            fg.Stock += quantity;
            _flow.UpdateFinishedGood(fg);
        }

        await _flow.AddFinishedGoodMovementAsync(new FinishedGoodMovement
        {
            ProductName = order.ProductName,
            Quantity = quantity,
            ProductionOrderId = order.Id,
            StageId = stage.Id,
            ActorUserId = actorUserId,
            Observations = observations
        }, cancellationToken);

        await _flow.AddMovementAsync(new ProductionOrderStageMovement
        {
            ProductionOrderId = order.Id,
            FromStageId = stage.Id,
            MovementType = "InventoryIn",
            Quantity = quantity,
            ActorUserId = actorUserId,
            Observations = observations
        }, cancellationToken);

        // Avance de producción sin consumir BOM de nuevo (registro paralelo)
        var toAdd = Math.Min(quantity, Math.Max(0, order.TotalQuantity - order.ProducedQuantity));
        if (toAdd > 0)
        {
            order.ProducedQuantity += toAdd;
            _orders.Update(order);
        }

        await FinalizarSiCumpleMetaAsync(order, unidadesPerdidasNuevas: 0, actorUserId, actorName, cancellationToken);

        await _lifecycle.SincronizarPrendasAsync(order, cancellationToken);

        await AddHistory(order.Id, ProductionHistoryEventType.PartialInventoryIn,
            $"Ingreso parcial a inventario: +{quantity} {order.ProductName} desde «{stage.Name}».",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken, quantity);

        return ServiceResult.Ok($"Ingresadas {quantity} unidades al inventario de producto terminado. Orden sigue abierta si falta meta.");
    }

    public async Task<IReadOnlyList<MaterialReingresableDto>> GetMaterialesReingresablesAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var lineas = await _materials.GetByOrderIdAsync(orderId, cancellationToken);
        var consumos = _consumos is null
            ? []
            : await _consumos.GetByOrderIdAsync(orderId, cancellationToken);

        return lineas
            .GroupBy(l => l.MaterialId)
            .Select(grupo =>
            {
                var delMaterial = grupo.ToList();
                var usados = consumos.Where(c => c.MaterialId == grupo.Key).ToList();
                var totales = DisponibilidadMaterialOrden.DelMaterial(delMaterial, usados);
                var primero = delMaterial[0];
                var unidad = primero.Material is null
                    ? primero.Unit.ToString()
                    : UnitHelper.ToDisplay(primero.Material.Unit);
                return new MaterialReingresableDto(
                    grupo.Key,
                    primero.Material?.Name ?? $"Material #{grupo.Key}",
                    unidad,
                    totales.Entregado,
                    totales.Consumido,
                    totales.Reingresado,
                    totales.Disponible);
            })
            .OrderBy(m => m.Nombre, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Sobrante de material entregado a la orden. No mueve unidades de prenda de la etapa.
    private async Task<ServiceResult> ApplyMaterialStageReentryAsync(
        int orderId,
        ProductionOrderStage stage,
        int materialId,
        decimal quantity,
        string? observations,
        int actorUserId,
        string actorName,
        CancellationToken cancellationToken)
    {
        var order = await _orders.GetByIdAsync(orderId, cancellationToken);
        if (order is null) return ServiceResult.Fail("Orden no encontrada.");

        var material = await _materialRepository.GetByIdAsync(materialId, cancellationToken);
        if (material is null) return ServiceResult.Fail("Material no encontrado.");
        if (_consumos is null)
            return ServiceResult.Fail("No se puede calcular el material disponible para reingresar.");

        var lineas = (await _materials.GetByOrderIdAsync(order.Id, cancellationToken))
            .Where(l => l.MaterialId == material.Id)
            .OrderBy(l => l.Id)
            .ToList();
        if (lineas.Count == 0)
            return ServiceResult.Fail($"«{material.Name}» no está en la orden {order.OrderNumber}.");

        var previos = (await _consumos.GetByOrderIdAsync(order.Id, cancellationToken))
            .Where(c => c.MaterialId == material.Id)
            .ToList();
        var totales = DisponibilidadMaterialOrden.DelMaterial(lineas, previos);
        if (quantity > totales.Disponible)
        {
            var disponible = totales.Disponible < 0 ? 0 : totales.Disponible;
            return ServiceResult.Fail(
                $"Solo se pueden reingresar {Numero(disponible)} de «{material.Name}»: se entregaron {Numero(totales.Entregado)}, se consumieron {Numero(totales.Consumido)} y ya se reingresaron {Numero(totales.Reingresado)}.");
        }

        var partes = new List<(ProductionOrderMaterialRequirement Linea, decimal Toma)>();
        var porColocar = quantity;
        foreach (var linea in lineas)
        {
            if (porColocar <= 0)
                break;

            var restante = DisponibilidadMaterialOrden.DeLaLinea(
                linea,
                DisponibilidadMaterialOrden.ConsumidoEnLinea(previos, linea.Id));
            if (restante <= 0)
                continue;

            var toma = Math.Min(restante, porColocar);
            partes.Add((linea, toma));
            porColocar -= toma;
        }

        if (porColocar > 0)
            return ServiceResult.Fail(
                $"Solo se pueden reingresar {Numero(Math.Max(0, totales.Disponible))} de «{material.Name}»: se entregaron {Numero(totales.Entregado)}, se consumieron {Numero(totales.Consumido)} y ya se reingresaron {Numero(totales.Reingresado)}.");

        foreach (var parte in partes)
        {
            parte.Linea.QuantityReentered += parte.Toma;
            _materials.Update(parte.Linea);
        }

        material.ReingresarUnidades(quantity);
        material.LastEntryDate = DateOnly.FromDateTime(DateTime.UtcNow);
        _materialRepository.Update(material);

        var referencia = $"Orden:{order.Id}/Etapa:{stage.Name}";
        await _stockMovements.AddAsync(new StockMovement
        {
            MaterialId = material.Id,
            FechaUtc = DateTime.UtcNow,
            UsuarioId = actorUserId,
            TipoMovimiento = StockMovementType.Entrada,
            Cantidad = quantity,
            StockResultante = material.Stock,
            Referencia = referencia,
            CostoUnitario = material.CostoPromedioPonderado > 0 ? material.CostoPromedioPonderado : null
        }, cancellationToken);

        // Quantity del movimiento de etapa es entero y cuenta prendas. El decimal queda en el historial.
        await _flow.AddMovementAsync(new ProductionOrderStageMovement
        {
            ProductionOrderId = order.Id,
            FromStageId = stage.Id,
            MovementType = "InventoryIn",
            Quantity = 0,
            ActorUserId = actorUserId,
            Observations = string.IsNullOrWhiteSpace(observations)
                ? $"Reingreso de material: {Numero(quantity)}"
                : $"{observations.Trim()} · {Numero(quantity)}"
        }, cancellationToken);

        await AddHistory(order.Id, ProductionHistoryEventType.PartialInventoryIn,
            $"Reingreso a plantaInventario: +{Numero(quantity)} «{material.Name}» desde «{stage.Name}».",
            actorUserId, actorName, stage.Id, stage.Name, cancellationToken, quantity: null);

        return ServiceResult.Ok($"Reingreso registrado: +{Numero(quantity)} de «{material.Name}» desde «{stage.Name}».");
    }

    private static string Numero(decimal valor) => valor.ToString("0.##", CultureInfo.InvariantCulture);

    private async Task AddHistory(
        int orderId,
        ProductionHistoryEventType type,
        string message,
        int? actorUserId,
        string? actorName,
        int? stageId,
        string? stageName,
        CancellationToken cancellationToken,
        int? quantity = null)
    {
        await _flow.AddHistoryAsync(new ProductionOrderHistoryEntry
        {
            ProductionOrderId = orderId,
            EventType = type,
            Message = message,
            ActorUserId = actorUserId,
            ActorUserName = actorName,
            StageId = stageId,
            StageName = stageName,
            Quantity = quantity
        }, cancellationToken);
    }

    private static int ComputeFlowPercent(IReadOnlyList<ProductionOrderStage> stages)
    {
        if (stages.Count == 0) return 0;
        var done = stages.Count(s => s.Status == ProductionStageStatus.Finalizado);
        return Math.Min(100, (int)Math.Round(done * 100m / stages.Count));
    }

    private async Task<string> BuildMrpHintAsync(ProductionOrder order, CancellationToken cancellationToken)
    {
        var snapshots = await _snapshots.GetByOrderIdAsync(order.Id, cancellationToken);
        if (snapshots.Count > 0)
            return string.Join(", ", snapshots.Select(s =>
                $"{s.MaterialName}: {s.QuantityPerUnit} {UnitHelper.ToDisplay(s.Unit)}"));

        var bom = await _boms.GetByProductAsync(order.ProductName, cancellationToken);
        return bom.Count > 0
            ? string.Join(", ", bom.Select(b => $"{b.Material.Name}: {b.QuantityPerUnit} {UnitHelper.ToDisplay(b.Unit)}"))
            : "N/A";
    }

    private static OrderMaterialLineDto MapMaterialLine(ProductionOrderMaterialRequirement line)
    {
        var stock = line.Material?.Stock ?? 0;
        var pending = line.QuantityPending;
        var availability = line.IsFullyDelivered || pending <= 0
            ? MaterialStockAvailability.Suficiente
            : stock <= 0 ? MaterialStockAvailability.SinExistencias
            : stock < pending ? MaterialStockAvailability.Insuficiente
            : MaterialStockAvailability.Suficiente;

        return new OrderMaterialLineDto(
            line.Id, line.MaterialId, line.Material?.Code ?? "", line.Material?.Name ?? "",
            line.QuantityRequired, line.QuantityDelivered, pending, stock, stock - pending,
            UnitHelper.ToDisplay(line.Unit), line.Unit, line.Observations, availability, line.IsFullyDelivered,
            line.Material?.CodigoAlmacen, line.Material?.Referencia, line.Material?.Categoria, line.Material?.TipoElemento);
    }
}
