using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

// Inspecciones de calidad ligadas a órdenes de producción
public class QualityService : IQualityService
{
    private readonly IQualityRepository _qualityRepository;
    private readonly IProductionOrderRepository _orderRepository;
    private readonly IProductionOrderService _orderService;
    private readonly IProductionFlowService _flow;
    private readonly IUnitOfWork _unitOfWork;

    public QualityService(
        IQualityRepository qualityRepository,
        IProductionOrderRepository orderRepository,
        IProductionOrderService orderService,
        IProductionFlowService flow,
        IUnitOfWork unitOfWork)
    {
        _qualityRepository = qualityRepository;
        _orderRepository = orderRepository;
        _orderService = orderService;
        _flow = flow;
        _unitOfWork = unitOfWork;
    }

    // C9: un solo dictamen. La clasificación se deriva del resultado (se conserva la columna para el historial).
    public static CalidadClasificacion ClasificacionDe(QualityResult result) => result switch
    {
        QualityResult.Aprobada => CalidadClasificacion.Bueno,
        QualityResult.Reproceso => CalidadClasificacion.Regular,
        _ => CalidadClasificacion.Malo
    };

    // Lista de inspecciones, las más recientes primero (Instructor: solo órdenes asignadas)
    public async Task<IReadOnlyList<QualityRecordDto>> GetRecordsAsync(
        int? viewerUserId = null,
        string? viewerRole = null,
        string? viewerName = null,
        CancellationToken cancellationToken = default)
    {
        var records = await _qualityRepository.GetAllAsync(cancellationToken);
        var filtered = new List<QualityRecord>();

        foreach (var r in records)
        {
            if (await _orderService.CanAccessOrderAsync(
                    r.ProductionOrderId, viewerUserId, viewerRole, viewerName, cancellationToken))
            {
                filtered.Add(r);
            }
        }

        return filtered
            .OrderByDescending(r => r.InspectionDate)
            .Select(r => new QualityRecordDto(
                r.ProductionOrder.OrderNumber,
                r.UnitsInspected,
                r.Result,
                r.InspectionDate,
                r.MotivoReproceso,
                r.Responsable,
                r.Clasificacion))
            .ToList();
    }

    // Guarda una inspección; si es reproceso pide motivo y responsable
    public async Task<ServiceResult> AddRecordAsync(
        CreateQualityRecordDto dto,
        int? viewerUserId = null,
        string? viewerRole = null,
        string? viewerName = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _orderService.CanAccessOrderAsync(
                dto.ProductionOrderId, viewerUserId, viewerRole, viewerName, cancellationToken))
            return ServiceResult.Fail("No tiene acceso a esta orden de producción.");

        // Acá reviso que la orden exista y las unidades sean válidas
        var order = await _orderRepository.GetByIdAsync(dto.ProductionOrderId, cancellationToken);
        if (order is null || dto.Units <= 0)
            return ServiceResult.Fail("Datos incompletos.");

        var inspectionDate = dto.Date == default
            ? DateOnly.FromDateTime(DateTime.Today)
            : dto.Date;
        if (inspectionDate > DateOnly.FromDateTime(DateTime.Today))
            return ServiceResult.Fail("La fecha de inspección no puede ser futura.");

        // Reproceso obliga motivo y responsable
        if (dto.Result == QualityResult.Reproceso)
        {
            // Sin motivo o responsable no guardo
            if (string.IsNullOrWhiteSpace(dto.MotivoReproceso) || string.IsNullOrWhiteSpace(dto.Responsable))
                return ServiceResult.Fail("Para reproceso indique motivo y responsable.");
        }

        if (viewerUserId is not > 0)
            return ServiceResult.Fail("Usuario responsable no válido.");

        // C8: primero se mueven las unidades inspeccionadas en el MES; si no se puede, no se registra nada.
        var movimiento = await _flow.ApplyQualityResultAsync(
            dto.ProductionOrderId,
            dto.Units,
            dto.Result,
            dto.MotivoReproceso,
            viewerUserId.Value,
            viewerName ?? string.Empty,
            viewerRole ?? string.Empty,
            cancellationToken);
        if (!movimiento.Success)
            return movimiento;

        // Armo la entidad con la fecha indicada en la inspección
        await _qualityRepository.AddAsync(new QualityRecord
        {
            ProductionOrderId = dto.ProductionOrderId,
            UnitsInspected = dto.Units,
            Result = dto.Result,
            Clasificacion = ClasificacionDe(dto.Result),
            MotivoReproceso = dto.Result == QualityResult.Aprobada ? null : dto.MotivoReproceso?.Trim(),
            Responsable = dto.Responsable?.Trim(),
            InspectionDate = inspectionDate
        }, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok($"Inspección registrada. {movimiento.Message}");
    }
}
