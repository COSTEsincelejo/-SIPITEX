using Sipitex.Domain.Enums;

namespace Sipitex.Application.DTOs;

// --- Inventario ---

// Material tal como se muestra en la tabla de inventario
public record MaterialDto(
    int Id,
    string Name,
    string UnitDisplay,
    MaterialUnit Unit,
    decimal Stock,
    MaterialStatus Status,
    decimal MinStock,
    bool IsLowStock,
    DateOnly LastEntryDate,
    decimal CostoAdquisicion = 0,
    int PlantaInventarioId = 0,
    string PlantaInventarioNombre = "",
    decimal CostoPromedioPonderado = 0,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    string? Subcategoria = null,
    string? Descripcion = null,
    string? Proveedor = null,
    TipoElemento TipoElemento = TipoElemento.Consumible);

// Fila de stock de una planta para el detalle del catálogo.
// EnFichaTecnica distingue Material (está en un BomItem) de Insumo (solo existe en la planta).
public record MaterialPlantaStockDto(
    string Code,
    string Name,
    MaterialUnit Unit,
    decimal Stock,
    decimal MinStock,
    bool EnFichaTecnica,
    int Id = 0,
    MaterialStatus Status = MaterialStatus.Bueno,
    DateOnly LastEntryDate = default,
    decimal CostoAdquisicion = 0,
    decimal CostoPromedioPonderado = 0,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    string? Subcategoria = null,
    string? Descripcion = null,
    string? Proveedor = null,
    TipoElemento TipoElemento = TipoElemento.Consumible);

// Datos para crear material nuevo (origen tipifica la Entrada del ledger).
// PlantaInventarioId 0 conserva el default de la entidad (planta 1) para altas que no vienen del detalle.
public record CreateMaterialDto(
    string Name,
    decimal Stock,
    MaterialUnit Unit,
    StockEntryOrigin Origen,
    decimal CostoAdquisicion = 0,
    int PlantaInventarioId = 0,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    string? Subcategoria = null,
    string? Descripcion = null,
    string? Proveedor = null,
    TipoElemento TipoElemento = TipoElemento.Consumible);

// Ajuste manual de stock; Origen obligatorio cuando NewStock > stock actual
public record AdjustStockDto(
    int MaterialId,
    decimal NewStock,
    StockEntryOrigin? Origen = null,
    decimal? PrecioUnitario = null);

// Edición de metadatos del material (nombre, unidad, mínimo) — no toca stock
public record UpdateMaterialDto(
    int MaterialId,
    string Name,
    MaterialUnit Unit,
    decimal MinStock,
    decimal? CostoAdquisicion = null,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    string? Subcategoria = null,
    string? Descripcion = null,
    string? Proveedor = null,
    TipoElemento TipoElemento = TipoElemento.Consumible);

// Cambiar estado físico del material
public record UpdateMaterialStatusDto(int MaterialId, MaterialStatus Status);

// Solicitud de material hacia plantaInventario (vista lista)
public record MaterialRequestDto(
    int Id,
    string MaterialName,
    decimal Quantity,
    string OrderNumber,
    RequestStatus Status);

// Crear solicitud: orden + material + cantidad
public record CreateMaterialRequestDto(int ProductionOrderId, int MaterialId, decimal Quantity);

// Movimiento del ledger de inventario (consulta de historial)
public record StockMovementDto(
    int Id,
    DateTime FechaUtc,
    string UsuarioNombre,
    int UsuarioId,
    StockMovementType TipoMovimiento,
    StockEntryOrigin? Origen,
    int MaterialId,
    string MaterialName,
    decimal Cantidad,
    decimal StockResultante,
    string? Referencia,
    decimal? CostoUnitario = null);

// --- Producción ---

// Orden de producción con avance y hint del BOM
public record ProductionOrderDto(
    int Id,
    string OrderNumber,
    string ProductName,
    int TotalQuantity,
    int ProducedQuantity,
    int ProgressPercent,
    OrderStatus Status,
    DateOnly Deadline,
    string MrpHint,
    OrderMaterialsStatus MaterialsStatus = OrderMaterialsStatus.NoAplica,
    bool HasMaterialRequirements = false,
    bool CanRegisterProduction = true,
    string? ClientName = null,
    string? CurrentStageName = null,
    int FlowProgressPercent = 0,
    int CombinedProgressPercent = 0,
    // Viewer: preparar materiales (BomProductInstructor ∪ etapa MES). Default true p/ Admin listados sin viewer.
    bool CanManageMaterials = true,
    // Viewer: producción/MES (CanAccessOrderAsync). Default true.
    bool CanOperateProduction = true,
    EstadoProducto EstadoProducto = EstadoProducto.MateriaPrima);

// Alta de orden nueva
public record CreateProductionOrderDto(
    string ProductName,
    int TotalQuantity,
    DateOnly Deadline,
    string? ClientName = null,
    // Si lo crea un Instructor, se asigna como responsable en etapas MES (visible vía scope gap #12/#7)
    int? ResponsibleInstructorUserId = null);

// Edición de los mismos campos de Create (gap #2)
public record UpdateProductionOrderDto(
    int OrderId,
    string ProductName,
    int TotalQuantity,
    DateOnly Deadline,
    string? ClientName = null);

public record OrderChangeLogDto(
    int Id,
    DateTime FechaUtc,
    string UsuarioNombre,
    int UsuarioId,
    string Campo,
    string? ValorAnterior,
    string? ValorNuevo);

// --- MRP / BOM ---

// Una línea del listado BOM
public record BomItemDto(string ProductName, string MaterialName, decimal QuantityPerUnit, string UnitDisplay);

// Producto que se puede elegir al crear una orden (nombre, código y tamaño del BOM)
public record ProductoElegibleOrdenDto(string Nombre, string Codigo, int Materiales);

// Fila del listado de ficha técnica
public record BomProductListItemDto(
    int Id,
    string ProductName,
    int MaterialCount,
    bool IsReference,
    bool HabilitadoParaOrdenes,
    string? Notes,
    IReadOnlyList<BomProductInstructorDto>? Instructors = null);

// Instructor asignado a una ficha técnica (BOM)
public record BomProductInstructorDto(int UserId, string Nombre);

// Línea editable de la receta
public record BomRecipeLineDto(
    int? ItemId,
    int? MaterialId,
    string? NewMaterialName,
    MaterialUnit? NewMaterialUnit,
    decimal QuantityPerUnit,
    MaterialUnit Unit);

// Alta / edición de ficha técnica (Fase A metadatos/tallas + Fase B piezas/medidas)
public record UpsertBomProductDto(
    string ProductName,
    bool IsReference,
    string? Notes,
    bool HabilitadoParaOrdenes,
    IReadOnlyList<BomRecipeLineDto> Lines,
    string? Referencia = null,
    string? Linea = null,
    string? TallaInicial = null,
    string? TipoEmpaque = null,
    string? DescripcionPrenda = null,
    DateOnly? FechaSolicitud = null,
    DateOnly? FechaElaboracion = null,
    int? AnioMuestrario = null,
    bool EsDisenoNuevo = false,
    bool EsReplica = false,
    bool EsBancoDeMuestras = false,
    string? Disenador = null,
    string? Patronista = null,
    string? Digitacion = null,
    IReadOnlyList<BomProductTallaDto>? Tallas = null,
    IReadOnlyList<BomProductPiezaDto>? Piezas = null,
    IReadOnlyList<BomProductMedidaDto>? Medidas = null,
    string? Codigo = null);

// Talla de ficha técnica (Fase A)
public record BomProductTallaDto(int? Id, string Nombre, int Orden);

// Pieza del patrón (Fase B)
public record BomProductPiezaDto(int? Id, string Nombre, int Cantidad, string Tela, int Orden);

// Valor de medida por talla (Fase B). TallaOrden/TallaNombre resuelven antes de persistir IDs.
public record BomProductMedidaValorDto(
    int? TallaId,
    int TallaOrden,
    string? TallaNombre,
    decimal? Valor);

// Fila de tabla de medidas (Fase B)
public record BomProductMedidaDto(
    int? Id,
    BomMedidaTipo Tipo,
    string Codigo,
    string Descripcion,
    string? Tolerancia,
    string? ComoMedir,
    int Orden,
    IReadOnlyList<BomProductMedidaValorDto> Valores);

// Detalle para la pantalla de edición
public record BomProductDetailDto(
    int Id,
    string ProductName,
    bool IsReference,
    string? Notes,
    bool HabilitadoParaOrdenes,
    IReadOnlyList<BomRecipeLineDetailDto> Lines,
    string? Referencia = null,
    string? Linea = null,
    string? TallaInicial = null,
    string? TipoEmpaque = null,
    string? DescripcionPrenda = null,
    DateOnly? FechaSolicitud = null,
    DateOnly? FechaElaboracion = null,
    int? AnioMuestrario = null,
    bool EsDisenoNuevo = false,
    bool EsReplica = false,
    bool EsBancoDeMuestras = false,
    string? Disenador = null,
    string? Patronista = null,
    string? Digitacion = null,
    IReadOnlyList<BomProductTallaDto>? Tallas = null,
    IReadOnlyList<BomProductPiezaDto>? Piezas = null,
    IReadOnlyList<BomProductMedidaDto>? Medidas = null);

public record BomRecipeLineDetailDto(
    int ItemId,
    int MaterialId,
    string MaterialName,
    decimal QuantityPerUnit,
    MaterialUnit Unit,
    string UnitDisplay,
    string MaterialCode = "");

public record FichaTecnicaMaterialDto(
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    decimal QuantityPerUnit,
    MaterialUnit Unit,
    string UnitDisplay);

public record FichaTecnicaMaterialsDto(
    int BomProductId,
    string ProductName,
    string? Referencia,
    bool HabilitadoParaOrdenes,
    IReadOnlyList<FichaTecnicaMaterialDto> Materials,
    string? Codigo = null);

public record ConsumoCostoLineaDto(decimal Cantidad, decimal CostoUnitario);

public record ConsumoCostoResumenDto(
    int ProductionOrderId,
    decimal CantidadTotal,
    decimal CostoPromedioPonderado,
    decimal CostoTotal);

public record ConsumoMaterialDto(
    int Id,
    int ProductionOrderId,
    string OrderNumber,
    int? GrupoConfeccionId,
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    decimal Cantidad,
    string UnitDisplay,
    DateTime FechaUtc,
    int ResponsableUserId,
    string ResponsableNombre,
    decimal CostoUnitario,
    decimal CostoTotal,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    TipoElemento? TipoElemento = null);

public record RegisterConsumoMaterialDto(
    int ProductionOrderId,
    int MaterialId,
    decimal Cantidad,
    int ResponsableUserId,
    int? GrupoConfeccionId = null,
    DateTime? FechaUtc = null);

// Resultado completo de simular MRP
public record MrpSimulationResultDto(
    string ProductName,
    decimal Quantity,
    IReadOnlyList<MrpLineDto> Lines);

// Una línea de la simulación (requerido vs disponible)
public record MrpLineDto(
    string MaterialName,
    decimal Required,
    decimal Available,
    decimal Deficit,
    string UnitDisplay,
    bool IsOk); // true si no hay déficit

// --- Fichas y sesiones ---

// Instructor asignado a una ficha (para chips / quitar / editar proceso)
public record FichaInstructorDto(int UserId, string Nombre, string? Proceso = null);

// Opción de instructor activo para selects
public record InstructorOptionDto(int Id, string Nombre);

// Ficha de formación / grupo de producción
public record FichaDto(
    int Id,
    string NumeroGrupo,
    string ProcessName,
    string InstructorName,
    string? AssignedOrderNumber,
    int? InstructorUserId = null,
    string Turno = "",
    IReadOnlyList<FichaInstructorDto>? Instructors = null);

// Datos para crear ficha (instructores = IDs de usuarios con rol Instructor)
public record CreateFichaDto(
    string NumeroGrupo,
    string ProcessName,
    IReadOnlyList<int> InstructorUserIds,
    string Turno,
    int? ProductionOrderId = null,
    string? AssignedOrderText = null);

// Sesión diaria registrada por el instructor
public record ProductionSessionDto(
    int Id,
    string NumeroGrupo,
    string OrderNumber,
    int Units,
    string Observations,
    DateTime SessionDate,
    string InstructorName,
    int? RegisteredByUserId = null,
    string Turno = "");

// Registrar producción desde formulario
public record RegisterProductionDto(int ProductionOrderId, int FichaId, int Units, string? Observations = null);

// --- Calidad ---

// Inspección ya guardada (vista lista)
public record QualityRecordDto(
    string OrderNumber,
    int Units,
    QualityResult Result,
    DateOnly Date,
    string? MotivoReproceso,
    string? Responsable,
    CalidadClasificacion Clasificacion = CalidadClasificacion.Bueno);

// Crear inspección nueva
public record CreateQualityRecordDto(
    int ProductionOrderId,
    int Units,
    QualityResult Result,
    string? MotivoReproceso = null,
    string? Responsable = null,
    DateOnly Date = default,
    CalidadClasificacion Clasificacion = CalidadClasificacion.Bueno);

// --- Dashboard ---

// KPIs del home
public record DashboardKpiDto(
    int TotalProduced,
    decimal QualityRate,
    int ActiveOrders,
    int PendingApprovalOrders,
    int LowStockCount,
    IReadOnlyList<ChartBarDto> ChartData,
    int CriticalStockCount = 0,
    int OkStockCount = 0,
    int ReprocesoCount = 0,
    int QualityApprovedUnits = 0,
    int QualityRejectedUnits = 0,
    decimal EfficiencyPercent = 0,
    int SinMinimoStockCount = 0);

// Una barra del gráfico de órdenes
public record ChartBarDto(string Label, int Produced, int Target);

// --- Requisitos del proyecto (matriz RF/RNF) ---

// Resumen de cumplimiento (cuántos cumplen, parcial, ausente)
public record RequirementSummaryDto(int Cumple, int Parcial, int Ausente);

// Requisito funcional individual
public record FunctionalRequirementDto(
    string Code,
    string Description,
    string Module,
    ComplianceStatus Status,
    string Observation);

// Requisito no funcional individual
public record NonFunctionalRequirementDto(
    string Code,
    string Description,
    ComplianceStatus Status,
    string Observation);

// Vista completa de la matriz RF/RNF
public record RequirementsViewDto(
    RequirementSummaryDto FunctionalSummary,
    RequirementSummaryDto NonFunctionalSummary,
    IReadOnlyList<FunctionalRequirementDto> Functional,
    IReadOnlyList<NonFunctionalRequirementDto> NonFunctional);

// --- SolicitudMaterial (PorGrupo SENA o InsumosLibres; paralelo a MaterialRequest) ---

// Ítem al crear una solicitud (MaterialId obligatorio solo si Tipo=PorFicha)
public record CreateDetalleSolicitudDto(
    int? MaterialId,
    decimal CantidadSolicitada,
    string? DescripcionItem = null);

// Alta de solicitud: Tipo discrimina validaciones (PorFicha vs InsumosLibres)
// PlantaInventarioId: InsumosLibres lo usa si viene (> 0); si es null, el servicio cae a PlantaInventario 1 (backfill AddPlantasInventario).
// PorFicha lo ignora y toma el PlantaInventarioId de los materiales. Si hay más de una plantaInventario entre los
// materiales, se rechaza (una solicitud = una plantaInventario), aunque el encargadoDeBodega tenga varias asignadas.
public record CreateSolicitudMaterialDto(
    SolicitudMaterialTipo Tipo,
    int? FichaId,
    int? ProductionOrderId,
    string? DescripcionLibre,
    IReadOnlyList<CreateDetalleSolicitudDto> Detalles,
    string? Observaciones = null,
    int? PlantaInventarioId = null);

// Fila del listado "Mis solicitudes" / cola PlantaInventario
public record SolicitudMaterialListItemDto(
    int Id,
    string Codigo,
    SolicitudMaterialTipo Tipo,
    string NumeroGrupo,
    SolicitudMaterialEstado Estado,
    DateTime FechaSolicitud,
    string SolicitanteNombre);

// Ítem en el detalle de una solicitud
public record DetalleSolicitudMaterialDto(
    int Id,
    string MaterialName,
    string? DescripcionItem,
    string UnitDisplay,
    decimal CantidadSolicitada,
    decimal? CantidadAprobada,
    DetalleSolicitudEstado EstadoItem,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    TipoElemento? TipoElemento = null);

// Detalle completo (cabecera + líneas)
public record SolicitudMaterialDetailDto(
    int Id,
    string Codigo,
    SolicitudMaterialTipo Tipo,
    string NumeroGrupo,
    string? DescripcionLibre,
    string SolicitanteNombre,
    SolicitudMaterialEstado Estado,
    DateTime FechaSolicitud,
    DateTime? FechaResolucion,
    string? Observaciones,
    IReadOnlyList<DetalleSolicitudMaterialDto> Detalles);

// Ítem para resolución en planta de inventario (incluye stock actual)
public record DetalleResolucionDto(
    int Id,
    string MaterialName,
    string? DescripcionItem,
    string UnitDisplay,
    decimal CantidadSolicitada,
    decimal StockDisponible,
    decimal? CantidadAprobada,
    DetalleSolicitudEstado EstadoItem,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    TipoElemento? TipoElemento = null);

// Detalle para EncargadoDeBodega (resolución)
public record SolicitudMaterialResolucionDto(
    int Id,
    string Codigo,
    SolicitudMaterialTipo Tipo,
    string NumeroGrupo,
    string? DescripcionLibre,
    string SolicitanteNombre,
    SolicitudMaterialEstado Estado,
    DateTime FechaSolicitud,
    string? Observaciones,
    string? EntregaCodigo,
    IReadOnlyList<DetalleResolucionDto> Detalles);

// Una línea del formulario de resolución (mapeo opcional para InsumosLibres)
public record ResolveDetalleDto(
    int DetalleId,
    decimal CantidadAprobada,
    int? MaterialId = null,
    string? NewMaterialName = null,
    MaterialUnit? NewMaterialUnit = null);

// Resultado genérico de operaciones del servicio (éxito/error + mensaje)
public record ServiceResult(bool Success, string? Message = null)
{
    public static ServiceResult Ok(string? message = null) => new(true, message);
    public static ServiceResult Fail(string message) => new(false, message);
}

// Fila de la bitácora global ActivityLog (quién / qué / cuándo)
public record ActivityLogDto(
    int Id,
    DateTime TimestampUtc,
    int UserId,
    string UserName,
    string Action,
    string Entity,
    string? EntityId,
    string? Details);

public record ActivityLogActorDto(int UserId, string UserName);

// --- Materiales de orden (plantaInventario) ---

public record OrderMaterialLineDto(
    int Id,
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    decimal QuantityRequired,
    decimal QuantityDelivered,
    decimal QuantityPending,
    decimal StockAvailable,
    decimal Difference, // Stock - QuantityPending (para lo que aún falta entregar)
    string UnitDisplay,
    MaterialUnit Unit,
    string? Observations,
    MaterialStockAvailability Availability,
    bool IsFullyDelivered,
    string? CodigoAlmacen = null,
    string? Referencia = null,
    string? Categoria = null,
    TipoElemento? TipoElemento = null);

public record OrderMaterialsDetailDto(
    int OrderId,
    string OrderNumber,
    string ProductName,
    OrderStatus Status,
    OrderMaterialsStatus MaterialsStatus,
    int TotalQuantity,
    int ProducedQuantity,
    bool CanRegisterProduction,
    bool CanEditRequirements,
    IReadOnlyList<OrderMaterialLineDto> Lines);

public record AddOrderMaterialDto(
    int OrderId,
    int MaterialId,
    decimal QuantityRequired,
    string? Observations);

public record DeliverOrderMaterialItemDto(int LineId, decimal QuantityToDeliver);

public record DeliverOrderMaterialsDto(
    int OrderId,
    IReadOnlyList<DeliverOrderMaterialItemDto> Items,
    string? Observations);

// --- Flujo MES de producción ---

public record OrderStageDto(
    int Id,
    string Name,
    int SortOrder,
    bool IsOptional,
    ProductionStageStatus Status,
    int? InstructorUserId,
    string? InstructorName,
    DateTime? StartedAtUtc,
    DateTime? CompletedAtUtc,
    string? Observations,
    int QuantityReceived,
    int QuantityProcessed,
    int QuantitySent,
    int QuantityWithdrawn,
    int QuantityAvailable,
    bool IsCurrent);

public record OrderHistoryDto(
    int Id,
    DateTime AtUtc,
    ProductionHistoryEventType EventType,
    string Message,
    string? ActorUserName,
    string? StageName,
    int? Quantity);

public record OrderStageMovementDto(
    int Id,
    string MovementType,
    int Quantity,
    DateTime AtUtc,
    string ActorName,
    string? FromStage,
    string? ToStage,
    string? Motive,
    string? Observations);

public record FinishedGoodMovementDto(
    int Id,
    string ProductName,
    decimal Quantity,
    DateTime AtUtc,
    string ActorName,
    string? Observations);

public record OrderMesDetailDto(
    int OrderId,
    string OrderNumber,
    string ProductName,
    string? ClientName,
    OrderStatus Status,
    OrderMaterialsStatus MaterialsStatus,
    int TotalQuantity,
    int ProducedQuantity,
    int QtyProgressPercent,
    int FlowProgressPercent,
    int CombinedProgressPercent,
    string? CurrentStageName,
    DateOnly Deadline,
    string MrpHint,
    decimal FinishedGoodStock,
    bool CanManageFlow,
    IReadOnlyList<OrderStageDto> Stages,
    IReadOnlyList<OrderMaterialLineDto> MaterialLines,
    IReadOnlyList<OrderHistoryDto> History,
    IReadOnlyList<OrderStageMovementDto> Movements,
    IReadOnlyList<FinishedGoodMovementDto> InventoryIns);

public record AddOrderStageDto(int OrderId, string Name, bool IsOptional = false);
public record AssignStageInstructorDto(int StageId, int? InstructorUserId);
public record ProcessStageUnitsDto(int StageId, int Quantity, string? Observations);
public record SendToNextStageDto(int FromStageId, int Quantity, string? Observations);
public record PartialInventoryInDto(int OrderId, int StageId, int Quantity, string? Observations);

// Reingreso desde etapa MES: material de planta de inventario (MaterialId) o producto terminado (MaterialId null)
public record StageReentryDto(
    int OrderId,
    int StageId,
    decimal Quantity,
    int? MaterialId,
    string? Observations);

public record MaterialReingresableDto(
    int MaterialId,
    string Nombre,
    string Unidad,
    decimal Entregado,
    decimal Consumido,
    decimal Reingresado,
    decimal Disponible);

public record PartialWithdrawalDto(
    int StageId,
    int Quantity,
    string Motive,
    string? Observations,
    int? AuthorizedByUserId);
public record UpsertStagePermissionDto(int UserId, string StageName, bool Allowed);

public record GarmentCostDto(
    int ProductionOrderId,
    string OrderNumber,
    int Volumen,
    decimal CostoMaterialesPorUnidad,
    decimal CostoMateriales,
    decimal HorasManoObra,
    decimal TarifaHora,
    decimal CostoManoObra,
    decimal Total,
    string Formula,
    bool TarifaConfigurada,
    bool CostoIncompleto = false,
    // C13: unidades recibidas en bodega; si aún no hay, el costo por prenda se estima sobre la meta.
    int UnidadesRecibidas = 0,
    bool CostoUnitarioSobreMeta = true,
    // C14: mano de obra solo como referencia (horas de grupos × tarifa). No suma al Total oficial.
    decimal CostoManoObraReferencia = 0,
    decimal TotalReferencia = 0);

public record GrupoConfeccionDto(
    int Id,
    int ProductionOrderId,
    string OrderNumber,
    int InstructorUserId,
    string InstructorNombre,
    DateOnly FechaRealizacion,
    TimeOnly HoraInicio,
    TimeOnly? HoraFin,
    int CantidadPrendas);

public record CreateGrupoConfeccionDto(
    int ProductionOrderId,
    int InstructorUserId,
    DateOnly FechaRealizacion,
    TimeOnly HoraInicio,
    TimeOnly? HoraFin = null,
    int CantidadPrendas = 0);

public record GrupoConsumoCruzadoDto(
    GrupoConfeccionDto Grupo,
    string OrderNumber,
    IReadOnlyList<ConsumoMaterialDto> Consumos);

public record ActaDetalleDto(
    int Id,
    ActaItemTipo ItemTipo,
    string Descripcion,
    decimal Cantidad,
    string? Unidad,
    int? MaterialId,
    int? ConsumoMaterialId,
    int? StockMovementId,
    int? ProductionOrderId,
    string? CodigoMaterial = null,
    string? PlantaInventario = null);

public record ActaMovimientoDto(
    int Id,
    string Numero,
    ActaTipo Tipo,
    ActaOrigen Origen,
    DateTime FechaUtc,
    string? Observaciones,
    int? ProductionOrderId,
    string? OrderNumber,
    EstadoProducto? EstadoProductoOrigen,
    EstadoProducto? EstadoProductoDestino,
    string EntregaNombre,
    string EntregaCargo,
    DateTime? EntregaConformidadUtc,
    byte[]? EntregaFirmaPng,
    string RecibeNombre,
    string RecibeCargo,
    DateTime? RecibeConformidadUtc,
    byte[]? RecibeFirmaPng,
    int CreadoPorUserId,
    string CreadoPorNombre,
    IReadOnlyList<ActaDetalleDto> Detalles,
    string? ProductoOrden = null,
    ActaEstado Estado = ActaEstado.Firmada,
    int? PlantaOrigenId = null,
    string? PlantaOrigenNombre = null,
    int? PlantaDestinoId = null,
    string? PlantaDestinoNombre = null,
    DateTime? AnuladaUtc = null,
    int? AnuladaPorUserId = null,
    string? AnuladaPorNombre = null,
    string? MotivoAnulacion = null);

public record CreateActaDto(
    ActaTipo Tipo,
    ActaOrigen Origen,
    string EntregaNombre,
    string EntregaCargo,
    bool EntregaConforme,
    string RecibeNombre,
    string RecibeCargo,
    bool RecibeConforme,
    int CreadoPorUserId,
    string? Observaciones = null,
    int? ProductionOrderId = null,
    EstadoProducto? EstadoOrigen = null,
    EstadoProducto? EstadoDestino = null,
    IReadOnlyList<int>? StockMovementIds = null,
    IReadOnlyList<int>? ConsumoIds = null,
    byte[]? EntregaFirmaPng = null,
    byte[]? RecibeFirmaPng = null,
    int? PlantaOrigenId = null,
    int? PlantaDestinoId = null);

public record PrendaTrazableListDto(
    int Id,
    string Codigo,
    int ProductionOrderId,
    string OrderNumber,
    string ProductName,
    string? Talla,
    EstadoProducto Estado,
    DateTime CreadoUtc);

public record PrendaTrazableEventDto(DateTime AtUtc, string Titulo, string Detalle);

public record PrendaTrazableDetailDto(
    int Id,
    string Codigo,
    int ProductionOrderId,
    string OrderNumber,
    string ProductName,
    string? Talla,
    EstadoProducto Estado,
    DateTime CreadoUtc,
    string CreadoPorNombre,
    string? Observaciones,
    string? Cliente,
    OrderStatus OrderStatus,
    int ProducedQuantity,
    int TotalQuantity,
    IReadOnlyList<string> MaterialesBom,
    IReadOnlyList<PrendaTrazableEventDto> Eventos,
    string? EtapaActual = null);

public record ServiceResult<T>(bool Success, string? Message, T? Value)
{
    public static ServiceResult<T> Ok(T value, string? message = null) => new(true, message, value);
    public static ServiceResult<T> Fail(string message) => new(false, message, default);
}


// C10: despacho de producto terminado de una orden.
public record DespachoDto(int ProductionOrderId, int Cantidad, string Destino, string? Observaciones = null);

public record DespachoResumenDto(int Recibidas, int Despachadas, int Disponibles);

// C11: traslado de material entre plantas de inventario.
public record TrasladoMaterialDto(int MaterialOrigenId, int PlantaDestinoId, decimal Cantidad, string? Observaciones = null);

public record TrasladoResultadoDto(
    int SalidaMovementId,
    int EntradaMovementId,
    int MaterialDestinoId,
    int PlantaOrigenId,
    int PlantaDestinoId,
    bool MaterialCreadoEnDestino);
