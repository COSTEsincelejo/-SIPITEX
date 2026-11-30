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

// Órdenes de producción: crear (con snapshot BOM), editar, cancelar, listar y registrar avance
public class ProductionOrderService : IProductionOrderService
{
    private readonly IProductionOrderRepository _orderRepository;
    private readonly IBomRepository _bomRepository;
    private readonly IProductionOrderBomSnapshotRepository _snapshotRepository;
    private readonly IOrderMaterialRequirementRepository _requirementRepository;
    private readonly IProductionFlowRepository _flowRepository;
    private readonly IProductionFlowService _flowService;
    private readonly IOrderChangeLogRepository _changeLogs;
    private readonly IFichaRepository _fichaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ProductionConsumptionService _consumptionService;
    private readonly ILogger<ProductionOrderService> _logger;

    public ProductionOrderService(
        IProductionOrderRepository orderRepository,
        IBomRepository bomRepository,
        IProductionOrderBomSnapshotRepository snapshotRepository,
        IOrderMaterialRequirementRepository requirementRepository,
        IProductionFlowRepository flowRepository,
        IProductionFlowService flowService,
        IOrderChangeLogRepository changeLogs,
        IFichaRepository fichaRepository,
        IUnitOfWork unitOfWork,
        ProductionConsumptionService consumptionService,
        ILogger<ProductionOrderService> logger)
    {
        _orderRepository = orderRepository;
        _bomRepository = bomRepository;
        _snapshotRepository = snapshotRepository;
        _requirementRepository = requirementRepository;
        _flowRepository = flowRepository;
        _flowService = flowService;
        _changeLogs = changeLogs;
        _fichaRepository = fichaRepository;
        _unitOfWork = unitOfWork;
        _consumptionService = consumptionService;
        _logger = logger;
    }

    // Lista órdenes con % de avance y hint desde snapshot (o BOM vivo si no hay snapshot)
    public async Task<IReadOnlyList<ProductionOrderDto>> GetOrdersAsync(
        int? viewerUserId = null,
        string? viewerRole = null,
        string? viewerName = null,
        CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepository.GetAllAsync(cancellationToken);
        HashSet<int>? productionIds = null;
        HashSet<int>? materialsIds = null;

        if (IsInstructorViewer(viewerRole, viewerUserId))
        {
            productionIds = await GetAssignedOrderIdsAsync(
                viewerUserId!.Value, viewerName, cancellationToken);
            materialsIds = await GetMaterialEligibleOrderIdsAsync(
                viewerUserId.Value, cancellationToken);
            orders = orders
                .Where(o => productionIds.Contains(o.Id) || materialsIds.Contains(o.Id))
                .ToList();
        }

        var result = new List<ProductionOrderDto>();

        foreach (var order in orders)
        {
            var hint = await BuildMrpHintAsync(order, cancellationToken);
            var pct = order.TotalQuantity > 0
                ? Math.Min(100, (int)Math.Round(order.ProducedQuantity * 100m / order.TotalQuantity))
                : 0;
            var reqs = await _requirementRepository.GetByOrderIdAsync(order.Id, cancellationToken);
            var stages = await _flowRepository.GetStagesByOrderAsync(order.Id, cancellationToken);
            var flowPct = stages.Count == 0
                ? 0
                : Math.Min(100, (int)Math.Round(
                    stages.Count(s => s.Status == ProductionStageStatus.Finalizado) * 100m / stages.Count));
            var combined = stages.Count == 0 ? pct : (pct + flowPct) / 2;
            var currentName = stages.FirstOrDefault(s => s.Id == order.CurrentStageId)?.Name
                              ?? stages.FirstOrDefault(s => s.Status != ProductionStageStatus.Finalizado)?.Name;

            var canOperateProduction = productionIds is null || productionIds.Contains(order.Id);
            var canManageMaterials = materialsIds is null || materialsIds.Contains(order.Id);
            // Admin/EncargadoDeBodega: ambos true (productionIds/materialsIds null). Instructor: flags por conjunto.

            result.Add(new ProductionOrderDto(
                order.Id,
                order.OrderNumber,
                order.ProductName,
                order.TotalQuantity,
                order.ProducedQuantity,
                pct,
                order.Status,
                order.Deadline,
                hint,
                order.MaterialsStatus,
                reqs.Count > 0,
                OrderMaterialService.CanRegisterProduction(order),
                order.ClientName,
                currentName,
                flowPct,
                combined,
                canManageMaterials,
                canOperateProduction,
                order.EstadoProducto));
        }

        return result;
    }

    public async Task<bool> CanAccessOrderAsync(
        int orderId,
        int? viewerUserId,
        string? viewerRole,
        string? viewerName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(viewerRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase)
            || string.Equals(viewerRole, UserRoles.EncargadoDeBodega, StringComparison.OrdinalIgnoreCase))
            return true;

        if (!IsInstructorViewer(viewerRole, viewerUserId))
            return false;

        var assignedIds = await GetAssignedOrderIdsAsync(
            viewerUserId!.Value, viewerName, cancellationToken);
        return assignedIds.Contains(orderId);
    }

    public async Task<ServiceResult> AuthorizeOrderMaterialsAsync(
        int orderId,
        int? viewerUserId,
        string? viewerRole,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(viewerRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase))
            return ServiceResult.Ok();

        if (!IsInstructorViewer(viewerRole, viewerUserId))
            return ServiceResult.Fail("No tiene permiso para gestionar materiales de esta orden.");

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");

        var instructorId = viewerUserId!.Value;
        var stages = await _flowRepository.GetStagesByOrderAsync(orderId, cancellationToken);
        var onStage = stages.Any(s => s.InstructorUserId == instructorId);
        if (onStage)
            return ServiceResult.Ok();

        var product = await _bomRepository.GetProductByNameAsync(order.ProductName, cancellationToken);
        var bomInstructors = product?.Instructors ?? [];
        if (bomInstructors.Any(i => i.UserId == instructorId))
            return ServiceResult.Ok();

        var anyStageAssignee = stages.Any(s => s.InstructorUserId is > 0);
        var anyBomInstructor = bomInstructors.Count > 0;
        if (!anyBomInstructor && !anyStageAssignee)
        {
            return ServiceResult.Fail(
                "La ficha técnica no tiene instructores habilitados y la orden no tiene etapa asignada.");
        }

        return ServiceResult.Fail(
            "No está habilitado en la ficha técnica ni asignado a una etapa de esta orden.");
    }

    public async Task<ServiceResult> CreateOrderAsync(CreateProductionOrderDto dto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.ProductName) || dto.TotalQuantity <= 0)
            return ServiceResult.Fail("Producto y cantidad son obligatorios.");

        var productName = dto.ProductName.Trim();
        var product = await _bomRepository.GetProductByNameAsync(productName, cancellationToken);
        if (product is null || product.Items.Count == 0)
            return ServiceResult.Fail("Producto no válido. Seleccione un producto con ficha técnica.");

        if (!product.HabilitadoParaOrdenes)
            return ServiceResult.Fail(
                $"El producto «{product.ProductName}» tiene ficha técnica incompleta o no habilitada para órdenes de producción.");

        // Correlativo atómico (tabla NumeracionesDocumento), no Count + 101.
        var orderNumber = await _orderRepository.NextOrderNumberAsync(cancellationToken);

        var order = new ProductionOrder
        {
            OrderNumber = orderNumber,
            ProductName = product.ProductName,
            ClientName = string.IsNullOrWhiteSpace(dto.ClientName) ? null : dto.ClientName.Trim(),
            TotalQuantity = dto.TotalQuantity,
            ProducedQuantity = 0,
            Status = OrderStatus.Pendiente,
            MaterialsStatus = OrderMaterialsStatus.NoAplica,
            Deadline = dto.Deadline
        };

        await _orderRepository.AddAsync(order, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken); // Necesito order.Id para el snapshot

        var snapshots = product.Items.Select(item => new ProductionOrderBomSnapshot
        {
            ProductionOrderId = order.Id,
            MaterialId = item.MaterialId,
            MaterialCode = item.Material.Code,
            MaterialName = item.Material.Name,
            QuantityPerUnit = item.QuantityPerUnit,
            Unit = item.Unit
        }).ToList();

        await _snapshotRepository.AddRangeAsync(snapshots, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Inicializa flujo MES (plantilla del producto o default) — no altera BOM/MRP
        await _flowService.EnsureStagesForOrderAsync(order.Id, "Sistema", cancellationToken);

        // Instructor creador: responsable en todas las etapas (compatible con filtro de alcance por InstructorUserId)
        if (dto.ResponsibleInstructorUserId is int instructorId && instructorId > 0)
        {
            var stages = await _flowRepository.GetStagesByOrderAsync(order.Id, cancellationToken);
            foreach (var stage in stages)
            {
                stage.InstructorUserId = instructorId;
                _flowRepository.UpdateStage(stage);
            }

            if (stages.Count > 0)
                await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Orden creada. OrdenId {OrdenId} Numero {OrderNumber} Cantidad {Cantidad} Estado {Estado}",
            order.Id,
            orderNumber,
            dto.TotalQuantity,
            order.Status);
        return ServiceResult.Ok($"Orden {orderNumber} creada (pendiente de aprobación).");
    }

    // Administrador o Instructor con Ordenes.Aprobar: Pendiente → EnProceso.
    // Al aprobar, la receta congelada × cantidad pasa a ser la lista de materiales que la bodega debe entregar.
    // Ya no hay órdenes nuevas sin materiales (modo libre): sin entrega completa no hay producción ni MES.
    public async Task<ServiceResult> ApproveOrderAsync(
        int orderId,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId <= 0)
            return ServiceResult.Fail("Usuario responsable no válido.");

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");

        if (order.Status != OrderStatus.Pendiente)
            return ServiceResult.Fail(
                order.Status == OrderStatus.EnProceso
                    ? "La orden ya está aprobada y en proceso."
                    : $"No se puede aprobar una orden en estado {order.Status}.");

        var lineasCreadas = await CrearLineasDeMaterialDesdeRecetaAsync(order, cancellationToken);
        var lineasExistentes = await _requirementRepository.GetByOrderIdAsync(order.Id, cancellationToken);
        if (lineasCreadas == 0 && lineasExistentes.Count == 0)
            return ServiceResult.Fail(
                "La orden no tiene materiales en su ficha técnica. Complete la receta en «Recetas de prendas (MRP)» antes de aprobarla.");

        if (lineasCreadas > 0 || order.MaterialsStatus == OrderMaterialsStatus.NoAplica)
            order.MaterialsStatus = OrderMaterialsStatus.PendienteRevisionPlantaInventario;

        var previous = order.Status.ToString();
        order.Status = OrderStatus.EnProceso;
        _orderRepository.Update(order);

        await _changeLogs.AddRangeAsync(
        [
            new OrderChangeLog
            {
                ProductionOrderId = order.Id,
                UsuarioId = actorUserId,
                FechaUtc = DateTime.UtcNow,
                Campo = nameof(ProductionOrder.Status),
                ValorAnterior = previous,
                ValorNuevo = OrderStatus.EnProceso.ToString()
            }
        ], cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Orden cambió de estado. OrdenId {OrdenId} Numero {OrderNumber} EstadoAnterior {EstadoAnterior} EstadoNuevo {EstadoNuevo} UsuarioId {UsuarioId}",
            order.Id,
            order.OrderNumber,
            previous,
            OrderStatus.EnProceso,
            actorUserId);
        return ServiceResult.Ok(
            $"Orden {order.OrderNumber} aprobada. La bodega debe entregar los materiales antes de iniciar producción.");
    }

    // Crea una línea de entrega por cada material de la receta que todavía no esté en la orden.
    // Usa el snapshot BOM de la orden; si no existe (órdenes antiguas), la ficha técnica vigente.
    // No guarda: el llamador confirma todo en un solo SaveChanges.
    private async Task<int> CrearLineasDeMaterialDesdeRecetaAsync(
        ProductionOrder order,
        CancellationToken cancellationToken)
    {
        var receta = new List<(int MaterialId, decimal QuantityPerUnit, MaterialUnit Unit)>();
        var snapshots = await _snapshotRepository.GetByOrderIdAsync(order.Id, cancellationToken) ?? [];
        if (snapshots.Count > 0)
        {
            receta.AddRange(snapshots.Select(s => (s.MaterialId, s.QuantityPerUnit, s.Unit)));
        }
        else
        {
            var product = await _bomRepository.GetProductByNameAsync(order.ProductName, cancellationToken);
            if (product is not null)
                receta.AddRange(product.Items.Select(i => (i.MaterialId, i.QuantityPerUnit, i.Unit)));
        }

        var existentes = await _requirementRepository.GetByOrderIdAsync(order.Id, cancellationToken) ?? [];
        var yaEnOrden = existentes.Select(e => e.MaterialId).ToHashSet();
        var creadas = 0;

        foreach (var item in receta)
        {
            if (!yaEnOrden.Add(item.MaterialId))
                continue;

            var requerido = item.QuantityPerUnit * order.TotalQuantity;
            if (requerido <= 0)
                continue;

            await _requirementRepository.AddAsync(new ProductionOrderMaterialRequirement
            {
                ProductionOrderId = order.Id,
                MaterialId = item.MaterialId,
                QuantityRequired = requerido,
                QuantityDelivered = 0,
                Unit = item.Unit,
                Observations = "Creado al aprobar la orden (receta de la ficha técnica)"
            }, cancellationToken);
            creadas++;
        }

        return creadas;
    }

    // Gap #2: editar campos de Create; un OrderChangeLog por campo modificado
    public async Task<ServiceResult> UpdateOrderAsync(
        UpdateProductionOrderDto dto,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId <= 0)
            return ServiceResult.Fail("Usuario responsable no válido.");

        if (string.IsNullOrWhiteSpace(dto.ProductName) || dto.TotalQuantity <= 0)
            return ServiceResult.Fail("Producto y cantidad son obligatorios.");

        var order = await _orderRepository.GetByIdAsync(dto.OrderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");

        if (order.Status is OrderStatus.Cancelada or OrderStatus.Finalizada)
            return ServiceResult.Fail("No se puede editar una orden cancelada o finalizada.");

        if (dto.TotalQuantity < order.ProducedQuantity)
            return ServiceResult.Fail(
                $"La cantidad total no puede ser menor a lo ya producido ({order.ProducedQuantity}).");

        var productName = dto.ProductName.Trim();
        var product = await _bomRepository.GetProductByNameAsync(productName, cancellationToken);
        if (product is null || product.Items.Count == 0)
            return ServiceResult.Fail("Producto no válido. Seleccione un producto con ficha técnica.");

        if (!product.HabilitadoParaOrdenes)
            return ServiceResult.Fail(
                $"El producto «{product.ProductName}» tiene ficha técnica incompleta o no habilitada para órdenes de producción.");

        var newClient = string.IsNullOrWhiteSpace(dto.ClientName) ? null : dto.ClientName.Trim();
        var changes = new List<OrderChangeLog>();
        var now = DateTime.UtcNow;

        void Track(string campo, string? anterior, string? nuevo)
        {
            if (string.Equals(anterior, nuevo, StringComparison.Ordinal))
                return;
            changes.Add(new OrderChangeLog
            {
                ProductionOrderId = order.Id,
                UsuarioId = actorUserId,
                FechaUtc = now,
                Campo = campo,
                ValorAnterior = anterior,
                ValorNuevo = nuevo
            });
        }

        Track(nameof(ProductionOrder.ProductName), order.ProductName, product.ProductName);
        Track(nameof(ProductionOrder.TotalQuantity), order.TotalQuantity.ToString(), dto.TotalQuantity.ToString());
        Track(nameof(ProductionOrder.Deadline), order.Deadline.ToString("yyyy-MM-dd"), dto.Deadline.ToString("yyyy-MM-dd"));
        Track(nameof(ProductionOrder.ClientName), order.ClientName, newClient);

        if (changes.Count == 0)
            return ServiceResult.Ok("Sin cambios.");

        var productChanged = !string.Equals(order.ProductName, product.ProductName, StringComparison.Ordinal);
        order.ProductName = product.ProductName;
        order.TotalQuantity = dto.TotalQuantity;
        order.Deadline = dto.Deadline;
        order.ClientName = newClient;
        _orderRepository.Update(order);

        if (productChanged)
        {
            var existing = await _snapshotRepository.GetByOrderIdAsync(order.Id, cancellationToken);
            if (existing.Count > 0)
                _snapshotRepository.RemoveRange(existing);

            var snapshots = product.Items.Select(item => new ProductionOrderBomSnapshot
            {
                ProductionOrderId = order.Id,
                MaterialId = item.MaterialId,
                MaterialCode = item.Material.Code,
                MaterialName = item.Material.Name,
                QuantityPerUnit = item.QuantityPerUnit,
                Unit = item.Unit
            }).ToList();
            await _snapshotRepository.AddRangeAsync(snapshots, cancellationToken);
        }

        await _changeLogs.AddRangeAsync(changes, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"Orden {order.OrderNumber} actualizada ({changes.Count} campo(s)).");
    }

    // Gap #2: soft-cancel. No revierte stock ni genera StockMovement.
    // EstadoProducto no tiene valor Cancelado: el ciclo de la prenda se queda donde iba.
    public async Task<ServiceResult> CancelOrderAsync(
        int orderId,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId <= 0)
            return ServiceResult.Fail("Usuario responsable no válido.");

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");

        if (order.Status == OrderStatus.Cancelada)
            return ServiceResult.Fail("La orden ya está cancelada.");

        if (order.Status == OrderStatus.Finalizada)
            return ServiceResult.Fail("No se puede cancelar una orden finalizada.");

        var previous = order.Status.ToString();
        order.Status = OrderStatus.Cancelada;
        _orderRepository.Update(order);

        await _changeLogs.AddRangeAsync(
        [
            new OrderChangeLog
            {
                ProductionOrderId = order.Id,
                UsuarioId = actorUserId,
                FechaUtc = DateTime.UtcNow,
                Campo = nameof(ProductionOrder.Status),
                ValorAnterior = previous,
                ValorNuevo = OrderStatus.Cancelada.ToString()
            }
        ], cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "Orden cambió de estado. OrdenId {OrdenId} Numero {OrderNumber} EstadoAnterior {EstadoAnterior} EstadoNuevo {EstadoNuevo} UsuarioId {UsuarioId}",
            order.Id,
            order.OrderNumber,
            previous,
            OrderStatus.Cancelada,
            actorUserId);
        return ServiceResult.Ok($"Orden {order.OrderNumber} cancelada. El stock entregado no se revierte automáticamente.");
    }

    public async Task<IReadOnlyList<OrderChangeLogDto>> GetChangeLogAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        var rows = await _changeLogs.GetByOrderIdAsync(orderId, cancellationToken);
        return rows.Select(c => new OrderChangeLogDto(
            c.Id,
            c.FechaUtc,
            c.Usuario?.Nombre ?? $"#{c.UsuarioId}",
            c.UsuarioId,
            c.Campo,
            c.ValorAnterior,
            c.ValorNuevo)).ToList();
    }

    public async Task<ServiceResult> RegisterProductionAsync(
        int orderId,
        int units,
        int actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (units <= 0) return ServiceResult.Fail("Cantidad inválida.");

        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);
        if (order is null)
            return ServiceResult.Fail("Orden no encontrada.");
        if (order.Status == OrderStatus.Pendiente)
            return ServiceResult.Fail("La orden está pendiente de aprobación del Administrador.");
        if (order.Status is OrderStatus.Finalizada or OrderStatus.Cancelada)
            return ServiceResult.Fail("Orden finalizada o cancelada.");

        // Gate: si la orden exige materiales de planta de inventario, deben estar entregados por completo
        if (!OrderMaterialService.CanRegisterProduction(order))
            return ServiceResult.Fail(
                "No se puede iniciar producción: hay materiales pendientes de entrega en planta de inventario.");

        var toAdd = Math.Min(units, order.TotalQuantity - order.ProducedQuantity);
        if (toAdd <= 0) return ServiceResult.Fail("La orden ya alcanzó su meta.");

        // Si plantaInventario ya entregó los materiales de la orden, no volver a descontar BOM (evita doble consumo)
        if (!OrderMaterialService.UsesWarehouseIssuedMaterials(order))
        {
            if (actorUserId <= 0)
                return ServiceResult.Fail(
                    "No se puede descontar inventario sin un usuario responsable. Inicie sesión e intente de nuevo.");

            var recipe = await ResolveRecipeForOrderAsync(order, cancellationToken);
            if (!await _consumptionService.ConsumeRecipeAsync(
                    recipe, toAdd, order.Id, actorUserId, cancellationToken))
                return ServiceResult.Fail("Consumo fallido: materiales insuficientes.");
        }

        var estadoAnterior = order.Status.ToString();
        ProductionConsumptionService.UpdateOrderProgress(order, toAdd);
        _orderRepository.Update(order);
        var conflicto = await GuardarEnTransaccionAsync(cancellationToken);
        if (conflicto is not null)
            return conflicto;

        if (!string.Equals(estadoAnterior, order.Status.ToString(), StringComparison.Ordinal))
        {
            _logger.LogInformation(
                "Orden cambió de estado. OrdenId {OrdenId} Numero {OrderNumber} EstadoAnterior {EstadoAnterior} EstadoNuevo {EstadoNuevo} UsuarioId {UsuarioId}",
                order.Id,
                order.OrderNumber,
                estadoAnterior,
                order.Status,
                actorUserId);
        }

        await _flowService.LogProductionRegisteredAsync(orderId, toAdd, null, cancellationToken);
        return ServiceResult.Ok($"Se registraron {toAdd} unidades.");
    }

    // Órdenes donde el instructor es responsable: etapa MES asignada o ficha ligada (BelongsToInstructor)
    private async Task<HashSet<int>> GetAssignedOrderIdsAsync(
        int instructorUserId,
        string? instructorName,
        CancellationToken cancellationToken)
    {
        var ids = new HashSet<int>();

        var allOrders = await _orderRepository.GetAllAsync(cancellationToken);
        foreach (var order in allOrders)
        {
            var stages = await _flowRepository.GetStagesByOrderAsync(order.Id, cancellationToken);
            if (stages.Any(s => s.InstructorUserId == instructorUserId))
                ids.Add(order.Id);
        }

        var fichas = await _fichaRepository.GetAllAsync(cancellationToken);
        foreach (var ficha in fichas)
        {
            if (ficha.ProductionOrderId is not int orderId || orderId <= 0)
                continue;
            if (BelongsToInstructor(ficha, instructorUserId, instructorName))
                ids.Add(orderId);
        }

        return ids;
    }

    // Materiales: etapa MES del instructor ∪ BomProductInstructor del producto de la orden
    private async Task<HashSet<int>> GetMaterialEligibleOrderIdsAsync(
        int instructorUserId,
        CancellationToken cancellationToken)
    {
        var ids = new HashSet<int>();
        var allOrders = await _orderRepository.GetAllAsync(cancellationToken);
        var products = await _bomRepository.GetProductsAsync(cancellationToken);
        var bomByName = products
            .GroupBy(p => p.ProductName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var order in allOrders)
        {
            var stages = await _flowRepository.GetStagesByOrderAsync(order.Id, cancellationToken);
            if (stages.Any(s => s.InstructorUserId == instructorUserId))
            {
                ids.Add(order.Id);
                continue;
            }

            if (bomByName.TryGetValue(order.ProductName, out var product)
                && product.Instructors.Any(i => i.UserId == instructorUserId))
            {
                ids.Add(order.Id);
            }
        }

        return ids;
    }

    private static bool IsInstructorViewer(string? viewerRole, int? viewerUserId) =>
        viewerUserId is > 0
        && string.Equals(viewerRole, UserRoles.Instructor, StringComparison.OrdinalIgnoreCase);

    // Misma regla que FichaService / SolicitudMaterialService
    private static bool BelongsToInstructor(Ficha ficha, int instructorUserId, string? instructorName)
    {
        if (ficha.Instructors.Any(i => i.UserId == instructorUserId))
            return true;

        if (ficha.InstructorUserId == instructorUserId)
            return true;

        return ficha.InstructorUserId is null
               && ficha.Instructors.Count == 0
               && !string.IsNullOrWhiteSpace(instructorName)
               && string.Equals(ficha.InstructorName, instructorName, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> BuildMrpHintAsync(ProductionOrder order, CancellationToken cancellationToken)
    {
        var snapshots = await _snapshotRepository.GetByOrderIdAsync(order.Id, cancellationToken);
        if (snapshots.Count > 0)
        {
            return string.Join(", ", snapshots.Select(s =>
                $"{s.MaterialName}: {s.QuantityPerUnit} {UnitHelper.ToDisplay(s.Unit)}"));
        }

        // Fallback legacy (órdenes anteriores al snapshot)
        var bom = await _bomRepository.GetByProductAsync(order.ProductName, cancellationToken);
        return bom.Count > 0
            ? string.Join(", ", bom.Select(b => $"{b.Material.Name}: {b.QuantityPerUnit} {UnitHelper.ToDisplay(b.Unit)}"))
            : "N/A";
    }

    private async Task<IReadOnlyList<ProductionConsumptionService.RecipeLine>> ResolveRecipeForOrderAsync(
        ProductionOrder order,
        CancellationToken cancellationToken)
    {
        var snapshots = await _snapshotRepository.GetByOrderIdAsync(order.Id, cancellationToken);
        if (snapshots.Count > 0)
        {
            return snapshots
                .Select(s => new ProductionConsumptionService.RecipeLine(s.MaterialId, s.QuantityPerUnit))
                .ToList();
        }

        var bom = await _bomRepository.GetByProductAsync(order.ProductName, cancellationToken);
        return bom
            .Select(b => new ProductionConsumptionService.RecipeLine(b.MaterialId, b.QuantityPerUnit))
            .ToList();
    }

    // El descuento de receta (cuando la orden no pasó por entrega de bodega) y el avance
    // se confirman juntos. Si otra operación movió el stock, no se guarda a medias.
    private async Task<ServiceResult?> GuardarEnTransaccionAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                ct => _unitOfWork.SaveChangesAsync(ct),
                cancellationToken);
            return null;
        }
        catch (ConflictoConcurrenciaStockException)
        {
            return ServiceResult.Fail(ConflictoConcurrenciaStockException.Mensaje);
        }
    }
}
