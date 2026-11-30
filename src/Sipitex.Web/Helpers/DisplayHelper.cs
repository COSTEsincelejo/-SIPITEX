using Sipitex.Application.Helpers;
using Sipitex.Domain.Enums;

namespace Sipitex.Web.Helpers;

// Esta clase ayuda a mostrar etiquetas visuales en la interfaz, como colores de estado.
public static class DisplayHelper
{
    public static string MaterialOpcion(
        string nombre,
        string? codigoAlmacen,
        string? referencia,
        string? categoria,
        TipoElemento tipoElemento,
        string? unidad = null,
        decimal? stock = null)
    {
        var partes = new List<string> { nombre };
        if (!string.IsNullOrWhiteSpace(codigoAlmacen))
            partes.Add(codigoAlmacen.Trim());
        if (!string.IsNullOrWhiteSpace(referencia))
            partes.Add(referencia.Trim());
        if (!string.IsNullOrWhiteSpace(categoria))
            partes.Add(categoria.Trim());
        partes.Add(tipoElemento.ToString());
        if (!string.IsNullOrWhiteSpace(unidad))
            partes.Add(unidad.Trim());
        if (stock is decimal cantidad)
            partes.Add("stock " + cantidad.ToString("0.##"));
        return string.Join(" · ", partes);
    }

    public static string? DetalleMaterial(
        string? codigoAlmacen,
        string? referencia,
        string? categoria,
        TipoElemento? tipoElemento = null)
    {
        var partes = new List<string>();
        if (!string.IsNullOrWhiteSpace(codigoAlmacen))
            partes.Add(codigoAlmacen.Trim());
        if (!string.IsNullOrWhiteSpace(referencia))
            partes.Add("Ref. " + referencia.Trim());
        if (!string.IsNullOrWhiteSpace(categoria))
            partes.Add(categoria.Trim());
        if (tipoElemento is TipoElemento tipo)
            partes.Add(tipo.ToString());
        return partes.Count == 0 ? null : string.Join(" · ", partes);
    }

    // Hash corto del deploy. Render inyecta RENDER_GIT_COMMIT; en local queda "local".
    public static string BuildLabel(string? commit = null)
    {
        commit ??= Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT");
        if (string.IsNullOrWhiteSpace(commit))
            return "local";

        var trimmed = commit.Trim();
        return trimmed.Length <= 7 ? trimmed : trimmed[..7];
    }

    // Devuelve la clase CSS del badge según el estado del material
    public static string BadgeClass(MaterialStatus status) => status switch
    {
        MaterialStatus.Bueno => "badge-success",
        MaterialStatus.Regular => "badge-warning",
        _ => "badge-danger" // Deteriorado u otro
    };

    // Colores para el estado de una orden de producción
    public static string BadgeClass(OrderStatus status) => status switch
    {
        OrderStatus.Finalizada => "badge-success",
        OrderStatus.EnProceso => "badge-info",
        OrderStatus.Pendiente => "badge-warning",
        _ => "badge-danger" // Cancelada
    };

    public static string BadgeClass(OrderMaterialsStatus status) => status switch
    {
        OrderMaterialsStatus.NoAplica => "badge-info",
        OrderMaterialsStatus.ListaParaProduccion => "badge-success",
        OrderMaterialsStatus.MaterialesValidados => "badge-info",
        OrderMaterialsStatus.EntregaParcial => "badge-warning",
        OrderMaterialsStatus.PendienteRevisionPlantaInventario => "badge-warning",
        _ => "badge-info"
    };

    public static string BadgeClass(ProductionStageStatus status) => status switch
    {
        ProductionStageStatus.Finalizado => "badge-success",
        ProductionStageStatus.EnProceso => "badge-info",
        ProductionStageStatus.Pausado => "badge-warning",
        _ => "badge-warning"
    };

    public static string BadgeClass(MaterialStockAvailability availability) => availability switch
    {
        MaterialStockAvailability.Suficiente => "badge-success",
        MaterialStockAvailability.Insuficiente => "badge-warning",
        MaterialStockAvailability.SinExistencias => "badge-danger",
        _ => "badge-info"
    };

    // Colores para solicitudes de material (pendiente/aprobada/rechazada)
    public static string BadgeClass(RequestStatus status) => status switch
    {
        RequestStatus.Pendiente => "badge-warning",
        RequestStatus.Aprobada => "badge-success",
        RequestStatus.Rechazada => "badge-danger",
        _ => "badge-info"
    };

    // Colores para SolicitudMaterial (flujo Ficha multi-ítem)
    public static string BadgeClass(SolicitudMaterialEstado status) => status switch
    {
        SolicitudMaterialEstado.Pendiente => "badge-warning",
        SolicitudMaterialEstado.AprobadaTotal => "badge-success",
        SolicitudMaterialEstado.AprobadaParcial => "badge-info",
        SolicitudMaterialEstado.Rechazada => "badge-danger",
        _ => "badge-info"
    };

    public static string BadgeClass(SolicitudMaterialTipo tipo) => tipo switch
    {
        SolicitudMaterialTipo.InsumosLibres => "badge-info",
        _ => "badge-success"
    };

    public static string StatusText(SolicitudMaterialTipo tipo) => tipo switch
    {
        SolicitudMaterialTipo.InsumosLibres => "Insumos libres",
        SolicitudMaterialTipo.PorFicha => "Por grupo SENA",
        _ => tipo.ToString()
    };

    public static string BadgeClass(DetalleSolicitudEstado status) => status switch
    {
        DetalleSolicitudEstado.Pendiente => "badge-warning",
        DetalleSolicitudEstado.Aprobado => "badge-success",
        DetalleSolicitudEstado.AprobadoParcial => "badge-info",
        DetalleSolicitudEstado.Rechazado => "badge-danger",
        _ => "badge-info"
    };

    public static string BadgeClass(StockMovementType type) => type switch
    {
        StockMovementType.Entrada => "badge-success",
        StockMovementType.Salida => "badge-warning",
        StockMovementType.Ajuste => "badge-info",
        StockMovementType.AprobacionSolicitud => "badge-warning",
        StockMovementType.TrasladoSalida => "badge-warning",
        StockMovementType.TrasladoEntrada => "badge-success",
        _ => "badge-info"
    };

    public static string Label(StockMovementType type) => type switch
    {
        StockMovementType.Entrada => "Entrada",
        StockMovementType.Salida => "Salida",
        StockMovementType.Ajuste => "Ajuste",
        StockMovementType.AprobacionSolicitud => "Aprobación solicitud",
        StockMovementType.TrasladoSalida => "Traslado (salida)",
        StockMovementType.TrasladoEntrada => "Traslado (entrada)",
        _ => type.ToString()
    };

    public static string Label(StockEntryOrigin? origin) => origin switch
    {
        StockEntryOrigin.Compra => "Compra",
        StockEntryOrigin.Devolucion => "Devolución",
        StockEntryOrigin.OtraFuenteAutorizada => "Otra fuente autorizada",
        null => "—",
        _ => origin.Value.ToString()
    };

    // Colores para resultados de inspección de calidad
    public static string BadgeClass(CalidadClasificacion clasificacion) => clasificacion switch
    {
        CalidadClasificacion.Bueno => "badge-success",
        CalidadClasificacion.Regular => "badge-warning",
        _ => "badge-danger"
    };

    public static string BadgeClass(EstadoProducto estado) => estado switch
    {
        EstadoProducto.ProductoTerminado or EstadoProducto.VentaEntrega => "badge-success",
        EstadoProducto.Calidad or EstadoProducto.Confeccion => "badge-info",
        _ => "badge-warning"
    };

    public static string BadgeClass(QualityResult result) => result switch
    {
        QualityResult.Aprobada => "badge-success",
        QualityResult.Reproceso => "badge-warning",
        _ => "badge-danger"
    };

    // Colores para cumplimiento normativo (si aplica en reportes)
    public static string BadgeClass(ComplianceStatus status) => status switch
    {
        ComplianceStatus.Cumple => "badge-success",
        ComplianceStatus.Parcial => "badge-warning",
        _ => "badge-danger"
    };

    // Texto legible en español; si no hay caso, deja el ToString del enum
    public static string StatusText(Enum value) => value switch
    {
        OrderStatus.EnProceso => "En proceso",
        OrderStatus.Pendiente => "Pendiente",
        OrderStatus.Finalizada => "Finalizada",
        OrderStatus.Cancelada => "Cancelada",
        // NoAplica: sin líneas de entrega de planta. El BOM puede existir (ver MRP sugerido).
        OrderMaterialsStatus.NoAplica => "Sin asignación de planta",
        OrderMaterialsStatus.PendienteRevisionPlantaInventario => "Pendiente revisión planta de inventario",
        OrderMaterialsStatus.MaterialesValidados => "Materiales validados",
        OrderMaterialsStatus.EntregaParcial => "Entrega parcial",
        OrderMaterialsStatus.ListaParaProduccion => "Lista para producción",
        MaterialStockAvailability.Suficiente => "Stock suficiente",
        MaterialStockAvailability.Insuficiente => "Stock insuficiente",
        MaterialStockAvailability.SinExistencias => "Sin existencias",
        ProductionStageStatus.Pendiente => "Pendiente",
        ProductionStageStatus.EnProceso => "En proceso",
        ProductionStageStatus.Pausado => "Pausado",
        ProductionStageStatus.Finalizado => "Finalizado",
        RequestStatus.Pendiente => "Pendiente",
        RequestStatus.Aprobada => "Aprobada",
        RequestStatus.Rechazada => "Rechazada",
        SolicitudMaterialEstado.Pendiente => "Pendiente",
        SolicitudMaterialEstado.AprobadaTotal => "Aprobada total",
        SolicitudMaterialEstado.AprobadaParcial => "Aprobada parcial",
        SolicitudMaterialEstado.Rechazada => "Rechazada",
        DetalleSolicitudEstado.Pendiente => "Pendiente",
        DetalleSolicitudEstado.Aprobado => "Aprobado",
        DetalleSolicitudEstado.AprobadoParcial => "Aprobado parcial",
        DetalleSolicitudEstado.Rechazado => "Rechazado",
        MaterialStatus.Bueno => "Bueno",
        MaterialStatus.Regular => "Regular",
        MaterialStatus.Deteriorado => "Deteriorado",
        QualityResult.Aprobada => "Aprobada",
        QualityResult.Reproceso => "Reproceso",
        QualityResult.Rechazada => "Rechazada",
        ActaTipo.Ingreso => "Ingreso",
        ActaTipo.Egreso => "Egreso",
        ActaOrigen.Manual => "Manual",
        ActaOrigen.Stock => "Movimientos de stock",
        ActaOrigen.Consumo => "Consumo de materiales",
        ActaOrigen.EstadoProducto => "Transición de estado",
        ActaItemTipo.Material => "Material",
        ActaItemTipo.ProductoEnProceso => "Producto en proceso",
        ActaItemTipo.ProductoTerminado => "Producto terminado",
        ActaEstado.PendienteFirma => "Pendiente de firma",
        ActaEstado.Firmada => "Firmada",
        ActaEstado.Anulada => "Anulada",
        EstadoProducto.MateriaPrima => "Materia prima",
        EstadoProducto.Corte => "Corte",
        EstadoProducto.Confeccion => "Confección",
        EstadoProducto.Calidad => "Calidad",
        EstadoProducto.ProductoTerminado => "Producto terminado",
        EstadoProducto.VentaEntrega => "Venta / entrega",
        _ => value.ToString()
    };

    public static string LabelActivityAction(string? action) => action switch
    {
        "CreateUser" => "Crear usuario",
        "UpdateUser" => "Editar usuario",
        "ToggleUserStatus" => "Activar/desactivar usuario",
        "DeleteUser" => "Eliminar usuario",
        "AceptarPoliticaDatos" => "Aceptar política de datos",
        "SolicitarActualizacionDatos" => "Solicitar rectificación de datos",
        "SolicitarSupresionDatos" => "Solicitar supresión de datos",
        "SolicitarRevocatoriaDatos" => "Solicitar revocatoria de autorización",
        "CreateBodega" => "Crear planta de inventario",
        "CreatePlantaInventario" => "Crear planta de inventario",
        "UpdateBodega" => "Renombrar planta de inventario",
        "UpdatePlantaInventario" => "Renombrar planta de inventario",
        "DeleteBodega" => "Eliminar planta de inventario",
        "DeletePlantaInventario" => "Eliminar planta de inventario",
        "ReactivatePlantaInventario" => "Reactivar planta de inventario",
        "ReassignPlantaInventario" => "Reasignar planta de inventario",
        "CreateOrder" => "Crear orden",
        "UpdateOrder" => "Editar orden",
        "ApproveOrder" => "Aprobar orden",
        "CancelOrder" => "Cancelar orden",
        "CreateBom" => "Crear ficha técnica",
        "UpdateBom" => "Editar ficha técnica",
        "DeleteBom" => "Eliminar ficha técnica",
        "AssignBomInstructor" => "Asignar instructor a BOM",
        "RemoveBomInstructor" => "Quitar instructor de BOM",
        "RegisterConsumoMaterial" => "Registrar consumo de material",
        "FirmarActaRecibe" => "Firmar acta como quien recibe",
        "AnularActa" => "Anular acta",
        "ChangeProductState" => "Cambio de estado de producto",
        "Create" => "Crear",
        "Update" => "Editar",
        "Delete" => "Eliminar",
        _ => string.IsNullOrWhiteSpace(action) ? "—" : action
    };

    public static string LabelActivityEntity(string? entity) => entity switch
    {
        "User" => "Usuario",
        "Bodega" => "Planta de inventario",
        "PlantaInventario" => "Planta de inventario",
        "ProductionOrder" => "Orden de producción",
        "BomProduct" => "Ficha técnica (BOM)",
        "ConsumoMaterial" => "Consumo de material",
        "Material" => "Material",
        "GrupoConfeccion" => "Grupo de confección",
        "QualityRecord" => "Registro de calidad",
        "ActaMovimiento" => "Acta de movimiento",
        "PrendaTrazable" => "Prenda trazable",
        "AppSetting" => "Configuración",
        _ => string.IsNullOrWhiteSpace(entity) ? "—" : entity
    };

    public static string BadgeClass(ActaEstado estado) => estado switch
    {
        ActaEstado.Firmada => "badge-success",
        ActaEstado.PendienteFirma => "badge-warning",
        ActaEstado.Anulada => "badge-danger",
        _ => "badge-neutral"
    };

    public static string BadgeClass(StockNivel nivel) => nivel switch
    {
        StockNivel.Ok => "badge-success",
        StockNivel.Bajo => "badge-warning",
        StockNivel.Critico => "badge-danger",
        StockNivel.SinMinimo => "badge-neutral",
        _ => "badge-neutral"
    };

    public static string StatusText(StockNivel nivel) => StockNivelHelper.Etiqueta(nivel);
}
