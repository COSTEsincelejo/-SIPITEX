using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Web.Authorization;

namespace Sipitex.Web;

// Método de extensión para registrar servicios sin llenar Program.cs de líneas
public static class ApplicationServiceExtensions
{
    // Registra los servicios de aplicación en el contenedor de DI
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentPlantaInventarioAccessor, CurrentPlantaInventarioAccessor>();
        services.AddScoped<IAuditActorAccessor, HttpAuditActorAccessor>();
        // Consumo de materiales en producción
        services.AddScoped<ProductionConsumptionService>();

        // Inventario y solicitudes de material (MaterialRequest legacy)
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<IStockMovementService, StockMovementService>();
        services.AddScoped<IProductionOrderService, ProductionOrderService>();
        services.AddScoped<IOrderMaterialService, OrderMaterialService>();
        services.AddScoped<IProductionFlowService, ProductionFlowService>();

        // SolicitudMaterial (flujo Ficha multi-ítem; paralelo a MaterialRequest)
        services.AddScoped<ICodigoGeneradorService, CodigoGeneradorService>();
        services.AddScoped<ISolicitudMaterialApprovalService, SolicitudMaterialApprovalService>();
        services.AddScoped<ISolicitudMaterialService, SolicitudMaterialService>();

        // MRP y fichas de producción
        services.AddScoped<IMrpService, MrpService>();
        services.AddScoped<IBomCatalogService, BomCatalogService>();
        services.AddScoped<IMaterialConsumptionCostService, MaterialConsumptionCostService>();
        services.AddScoped<IInsumoCostoService, InsumoCostoService>();
        services.AddScoped<IMaterialConsumptionService, MaterialConsumptionService>();
        services.AddScoped<IProductStateMachine, ProductStateMachine>();
        services.AddScoped<IProductLifecycleService, ProductLifecycleService>();
        services.AddScoped<IGrupoConfeccionService, GrupoConfeccionService>();
        services.AddScoped<IGarmentCostingService, GarmentCostingService>();
        services.AddScoped<IDespachoService, DespachoService>();
        services.AddScoped<ITrasladoMaterialService, TrasladoMaterialService>();
        services.AddScoped<ICostingSettingsService, CostingSettingsService>();
        services.AddScoped<IActaMovimientoService, ActaMovimientoService>();
        services.AddScoped<ITrazabilidadService, TrazabilidadService>();
        services.AddScoped<IActividadInstructorService, ActividadInstructorService>();
        services.AddScoped<IFichaService, FichaService>();
        services.AddScoped<IFichaService, FichaService>();

        // Control de calidad y estadísticas del dashboard
        services.AddScoped<IQualityService, QualityService>();
        services.AddScoped<IStatisticsService, StatisticsService>();
        services.AddScoped<IPendientesService, PendientesService>();

        // Cuentas de usuario, plantasInventario y recuperar contraseña
        services.AddScoped<IUserAccountService, UserAccountService>();
        services.AddScoped<IPlantaInventarioService, PlantaInventarioService>();
        services.AddScoped<IPlantaInventarioReassignmentService, PlantaInventarioReassignmentService>();
        services.AddScoped<IInventarioPlantaService, InventarioPlantaService>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();

        // Alertas por correo y evaluación programada
        services.AddScoped<IAlertService, AlertService>();

        return services;
    }
}
