# Fase 1 — Análisis de requisitos (Cascada)

**Proyecto:** SIPITEX · CMTC SENA ADSO  
**Versión documento:** 1.0

## 1.1 Objetivo del sistema

Gestionar la producción textil del centro: inventario de materias primas, órdenes de producción, MRP, fichas de aprendices, control de calidad y reportes KPI.

## 1.2 Actores

| Actor | Responsabilidad |
|-------|-----------------|
| Administrador | Usuarios y permisos, crear y aprobar órdenes, etapas, traslados entre plantas, costeo, reportes |
| Instructor | Solicitud de materiales, operación de etapas (MES) y control de calidad. Con permiso: crear órdenes (`Ordenes.Crear`) y aprobarlas (`Ordenes.Aprobar`) |
| Encargado de bodega | Entradas/salidas, aprobación de solicitudes, entrega de materiales a las órdenes, recepción del producto terminado y despacho. No aprueba órdenes |

El **control de calidad** es una función (pantalla `/Calidad`), no un rol: la ejercen el Administrador y el Instructor.

## 1.3 Requisitos funcionales (RF01–RF20)

| ID | Módulo | Descripción | Prioridad |
|----|--------|-------------|-----------|
| RF01 | Usuarios | CRUD usuarios por rol | Alta |
| RF02 | Usuarios | Autenticación JWT | Alta |
| RF03 | Inventario | Registrar entradas con fecha | Media |
| RF04 | Inventario | Consultar stock en tiempo real | Alta |
| RF05 | Inventario | Estado del material | Media |
| RF06 | Salida | Solicitud de materiales | Alta |
| RF07 | Salida | Aprobación encargado de bodega | Alta |
| RF08 | Salida | Trazabilidad por orden | Media |
| RF09 | Órdenes | Crear órdenes de producción | Alta |
| RF10 | Órdenes | Estados de orden | Media |
| RF11 | Órdenes | Cálculo MRP automático | Alta |
| RF12 | Fichas | Ficha ↔ proceso | Alta |
| RF13 | Fichas | Múltiples fichas por instructor | Baja |
| RF14 | Producción | Sesión diaria con observaciones | Media |
| RF15 | Producción | Avance vs meta | Alta |
| RF16 | Calidad | Criterios por tipo de prenda | Media |
| RF17 | Calidad | Trazabilidad reproceso | Media |
| RF18 | Estadísticas | Reportes por período/instructor | Media |
| RF19 | Estadísticas | Consumo de materiales | Alta |
| RF20 | Estadísticas | Dashboard KPI | Alta |

## 1.4 Requisitos no funcionales (RNF01–RNF08)

| ID | Descripción |
|----|-------------|
| RNF01 | Carga < 2 s en intranet |
| RNF02 | JWT con expiración |
| RNF03 | Control de acceso por rol |
| RNF04 | Acceso desde PCs de la red |
| RNF05 | UI responsiva |
| RNF06 | Código modular |
| RNF07 | Docker Compose |
| RNF08 | Integridad transaccional |

## 1.5 Entregable de fase

Documento de requisitos aprobado → base para diseño (Fase 2).

La matriz de cumplimiento RF/RNF se documenta en este archivo y se siembra en la base de datos para referencia del proyecto.

## 1.6 Módulos posteriores (ya implementados)

Además del alcance original RF01–RF20, el código incluye:

| Módulo | Controller | Uso |
|--------|------------|-----|
| Plantas de inventario | `PlantasInventarioController` | Stock, resumen, ficha técnica del material y catálogo de plantas |
| Solicitudes de planta | `PlantasInventarioSolicitudesController` | Cola de `SolicitudMaterial` por planta y rol |
| Órdenes de planta | `PlantasInventarioOrdenesController` | Entrega y reingreso de materiales de orden |
| Grupos de confección | `GruposConfeccionController` | Horas y prendas para la referencia de mano de obra |
| Consumos | `ConsumosController` | Consumo real (no solo teórico BOM) |
| Costeo | `CostosController` | Costo de prenda por materiales; la tarifa de mano de obra es solo referencia (ver 1.7) |
| Actas | `ActasController` | Ingreso/egreso con firma gráfica |
| Trazabilidad | `TrazabilidadController` | Código único de prenda |
| Auditoría | `AuditoriaController` | Trazabilidad de acciones críticas |
| Solicitudes de ficha | `SolicitudesMaterialController` | Pedidos multi-ítem desde ficha o insumos libres |
| Búsqueda | `BusquedaController` | API JSON del buscador |
| Inicio | `HomeController` | Landing y error |

| Despacho | `OrdenesController.Despachar` | Salida del producto terminado recibido en bodega |
| Traslados | `PlantasInventarioController.Trasladar` | Mover material entre plantas (salida + entrada + acta) |

Detalle de mapeo: [`03-Implementacion.md`](03-Implementacion.md).

## 1.7 Flujo oficial de producción (reglas vigentes)

Estas reglas quedaron implementadas y probadas en los PR #164 a #168 (noviembre 2026). Son la referencia para corregir cualquier documento o pantalla que diga otra cosa.

1. **Crear orden** — Administrador, o Instructor con `Ordenes.Crear`. Queda en *Pendiente*.
2. **Aprobar orden** — Administrador, o Instructor con `Ordenes.Aprobar` (y acceso a esa orden). Al aprobar se crean las líneas de material desde la receta del producto. Si la receta está vacía, no se aprueba. El Encargado de bodega no aprueba.
3. **Entregar materiales** — la bodega entrega las líneas de la orden. El costo de entrega queda guardado en la línea.
4. **Producir en el MES** — las etapas no se pueden operar hasta que los materiales estén entregados. El avance de la orden **solo** se mueve en el MES; registrar una sesión de ficha no avanza la orden.
5. **Control de calidad** — un solo dictamen por unidades: *Aprobada* pasa a la siguiente etapa, *Reproceso* vuelve a Confección, *Rechazada* es merma y se descuenta de la meta (igual que una unidad retirada con motivo).
6. **Recibir en bodega** — el Encargado de bodega o el Administrador recibe el producto terminado, y solo desde la última etapa. La orden pasa sola a *Finalizada* cuando lo recibido llega a la **meta efectiva** = cantidad total − merma − retiros. Si la última unidad pendiente sale rechazada, la orden se finaliza en ese momento.
7. **Despachar** — el Encargado de bodega o el Administrador despacha prendas recibidas, sin superar lo que hay en bodega sin despachar.

**Costo oficial de la prenda:** solo materiales, valorados al costo de entrega (o al de la solicitud cargada a la orden). Costo por prenda = materiales ÷ unidades recibidas; mientras no haya recibidas se muestra un estimado sobre la meta. La mano de obra (tarifa × horas) se muestra como **referencia** y no suma al costo oficial.

**Estado de cada prenda:** se reparte según las unidades en proceso de cada etapa y el producto terminado, sin contar las despachadas.

**Traslados entre plantas:** solo el Administrador. Genera un movimiento de salida en la planta origen y uno de entrada en la destino, y abre el acta con los movimientos precargados.

