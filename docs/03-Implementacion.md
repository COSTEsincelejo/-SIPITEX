# Fase 3 — Implementación (Cascada)

## 3.1 Mapeo módulo → código

Cada controlador de `src/Sipitex.Web/Controllers` y su función:

| Módulo UI | Ruta | Controller | Servicio | Función |
|-----------|------|------------|----------|---------|
| Inicio | `/Home` | `HomeController` | — | Landing autenticada, privacidad y página de error |
| Inventario (legado) | `/Inventario` redirige a `/PlantasInventario/Index`. `/Inventario/Movimientos` redirige a `/PlantasInventario/Movimientos`. `/Inventario/Importar` sigue en `InventarioController` | `InventarioController` | `InventarioImportService` | Importación Excel del administrador |
| Órdenes | `/Ordenes` | `OrdenesController` | `ProductionOrderService`, `ProductionFlowService` | Crear/aprobar/cancelar órdenes y flujo MES |
| MRP | `/Mrp` | `MrpController` | `MrpService`, `BomCatalogService` | Ficha técnica y simulación de requerimientos |
| Fichas | `/Fichas` | `FichasController` | `FichaService` | Grupos SENA, sesiones de producción |
| Solicitudes (ficha) | `/SolicitudesMaterial` | `SolicitudesMaterialController` | `SolicitudMaterialService` | Solicitudes multi-ítem por ficha o insumos libres |
| Plantas de inventario | `/PlantasInventario` | `PlantasInventarioController` | `InventarioPlantaService`, `PlantaInventarioService` | Consulta de stock, resumen, ficha del material y catálogo de plantas |
| Solicitudes de planta | `/PlantasInventarioSolicitudes` | `PlantasInventarioSolicitudesController` | `SolicitudMaterialService` | Cola de aprobación por planta / rol |
| Órdenes de planta | `/PlantasInventarioOrdenes` | `PlantasInventarioOrdenesController` | `OrderMaterialService`, `ProductionFlowService` | Entrega de materiales y reingreso |
| Grupos de confección | `/GruposConfeccion` | `GruposConfeccionController` | `GrupoConfeccionService` | Registro de horas y prendas por grupo |
| Consumos | `/Consumos` | `ConsumosController` | `MaterialConsumptionService` | Consumo real de materiales por orden |
| Costeo | `/Costos` | `CostosController` | `GarmentCostingService` | Costo estimado (histórico de compra + tarifa) |
| Actas | `/Actas` | `ActasController` | `ActaMovimientoService` | Actas de ingreso/egreso, firma gráfica y PDF |
| Trazabilidad | `/Trazabilidad` | `TrazabilidadController` | `TrazabilidadService` | Código único de prenda y línea de tiempo |
| Calidad | `/Calidad` | `CalidadController` | `QualityService` | Inspecciones y reproceso |
| Auditoría | `/Auditoria` | `AuditoriaController` | `ActivityLogService` | Consulta de activity log (Administrador) |
| Estadísticas | `/Estadisticas` | `EstadisticasController` | `StatisticsService` | KPIs y gráficos |
| Reportes | `/Reportes` | `ReportesController` | `ReportService` | PDF / Excel |
| Alertas | `/Alertas` | `AlertasController` | `AlertService` | Preferencias y evaluación de correo |
| Usuarios / login | `/Account` | `AccountController` | `UserAccountService` | Login, perfil y CRUD de usuarios |
| Búsqueda | `/api/busqueda` | `BusquedaController` | `BusquedaService` | Autocompletado del header |

El flujo MES (Trazo → Corte → Confección → Control de Calidad → Terminado) es el **único camino** para registrar avance de una orden (desde el PR #165 ya no existe `AddProduction`). Los diagramas de secuencia de órdenes en `docs/diagramas` describen el alta de la orden; el diagrama de casos de uso se regeneró el 2026-11-30. Reglas completas del flujo: [01-Requisitos §1.7](01-Requisitos.md#17-flujo-oficial-de-producción-reglas-vigentes).

## 3.2 Reglas de negocio implementadas

1. **Materiales de la orden:** al aprobar la orden se crean sus líneas desde la receta (BOM). El stock se descuenta **una sola vez**, cuando la bodega entrega; el consumo posterior no vuelve a descontar (#152).  
2. **Stock mínimo:** alerta visual cuando `Stock < MinStock`.  
3. **Solicitudes:** estado Pendiente → Aprobada descuenta inventario.  
4. **Órdenes:** nacen en Pendiente; el Administrador o un Instructor con `Ordenes.Aprobar` aprueba a EnProceso. El MES no opera hasta que los materiales estén entregados. `ProducedQuantity` sube solo al recibir en bodega desde la última etapa; al alcanzar la meta efectiva (`TotalQuantity` − unidades en movimientos `Withdraw`: merma de calidad y retiros) → Finalizada. Calidad: Aprobada pasa, Reproceso vuelve a Confección, Rechazada es merma. Despacho: no más de lo recibido sin despachar.  
5. **MRP:** calcula requerimiento neto = BOM × cantidad − stock disponible.  
6. **Costeo:** costo oficial = materiales al costo de entrega guardado en la línea (`CostoUnitarioEntrega`, promedio ponderado) o al de la solicitud cargada a la orden, ÷ unidades recibidas (estimado sobre la meta si aún no hay). Mano de obra = horas de grupo × tarifa (`Costing:LaborHourRate` o valor guardado en `/Costos`), **solo referencia**.  
7. **Actas:** conformidad con nombre, cargo, timestamp UTC y firma gráfica (PNG) de quien entrega y quien recibe.  
8. **Trazabilidad:** códigos únicos `SIP-{orden}-{consecutivo}` por prenda, consultables en `/Trazabilidad`.  
9. **Login:** 5 fallos (correo + IP) → bloqueo 15 minutos.  
10. **Traslados:** solo el Administrador; salida en la planta origen, entrada en la destino y acta precargada.

## 3.3 Seed de datos

`DbInitializer` aplica migraciones y siembra de forma idempotente la matriz RF/RNF y el catálogo CMTC. Materiales de ejemplo, BOM Camisa/Pantalón, órdenes OP-001/OP-002, fichas y usuarios `*@sipitex.test` solo entran con `SEED_DEMO_DATA=true` (o `Seed:DemoUsers=true` si la variable no está).

En producción, si no hay Administrador y `ADMIN_SEED_PASSWORD` es válida, se crea `admin@sipitex.local`. La contraseña no se imprime.

## 3.4 Entregable de fase

Código compilable en `src/` → pruebas (Fase 4).
