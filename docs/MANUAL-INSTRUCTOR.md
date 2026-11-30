# Manual del instructor

SIPITEX para el rol Instructor. Trabaja con las órdenes, fichas y calidad de su alcance (órdenes asignadas por etapa MES o ficha). No administra el catálogo de plantas ni importa Excel.

## Inicio: Mis pendientes

Al entrar, la pantalla **Mis pendientes** muestra lo que le toca: órdenes listas para producir y unidades que esperan calidad, cada una con su botón. Las tarjetas punteadas muestran lo que espera de otro rol: órdenes sin material (bodega) o sin aprobar (Administrador). Con el permiso `Ordenes.Aprobar` también ve las órdenes por aprobar.

## Órdenes de producción

El detalle de cada orden muestra arriba la **línea de 7 pasos** (Creada → Despachada) con el paso actual resaltado, y un panel **Siguiente paso** que dice si le toca a usted ("Te toca a ti") o a quién se espera, con el botón para hacerlo. El contenido está en pestañas: **Resumen**, **Materiales**, **Producción** (etapas del MES) e **Historial**; se abre la pestaña del paso en que va la orden.

1. Abra **Órdenes de producción**.
2. Vea solo las órdenes de las que es responsable (etapa asignada o ficha ligada).
3. Avance etapas MES según el flujo del taller. El estado de la prenda sigue la etapa. Las etapas se habilitan cuando la bodega entregó todos los materiales.
4. El avance de la orden lo marca la bodega al **recibir** el producto terminado desde la última etapa. El instructor no ingresa producto terminado.
5. Crear órdenes requiere el permiso extendido `Ordenes.Crear` (lo asigna el administrador). Sin ese permiso la pantalla de alta no está disponible.

## MRP / ficha técnica de la prenda

1. Consulte el BOM y, si tiene permiso `Mrp.Simular`, ejecute la simulación de requerimientos.
2. Crear o editar una ficha técnica (BOM) exige el permiso `Mrp.GestionarFichas`.
3. **Eliminar** un BOM solo lo puede hacer el administrador. Aunque tenga permiso de gestionar fichas, el borrado queda bloqueado.

## Fichas y producción

1. Abra **Fichas & producción**.
2. Registre la sesión de trabajo del grupo (unidades y observaciones). La sesión sirve para formación y reportes; **no** avanza la orden.
3. Use **Grupos de confección** para horas y prendas del grupo.
4. **Mis solicitudes** y **Solicitar insumos** piden material a la planta destino con descripción libre.

## Consumo de materiales

1. Abra **Consumo de materiales**.
2. Registre lo usado en una orden, hasta lo entregado menos lo ya consumido y lo reingresado.
3. El costo unitario queda congelado al promedio de ese momento.
4. No puede consumir en una orden finalizada o cancelada.

## Control de calidad

1. Abra **Control de calidad**.
2. Registre la inspección solo sobre órdenes a las que tiene acceso.
3. Se inspeccionan las unidades que están en la etapa **Control de Calidad** de la orden. Desde el detalle de la orden, el botón **Inspeccionar →** abre este módulo con la orden elegida.
4. Hay un solo **dictamen** por inspección:
    - **Aprobada**: esas unidades pasan a **Terminado**, donde la bodega las recibe.
    - **Reproceso**: solo esas unidades vuelven a **Confección**. Exige motivo y responsable.
    - **Rechazada**: esas unidades salen como merma y se descuentan de la meta. La orden se cierra cuando la bodega recibe lo que queda (por ejemplo, 19 de 20 si se rechazó 1).
5. No se pueden inspeccionar más unidades de las que hay en la etapa de calidad. Las unidades no salen de calidad con «Enviar →»; solo con una inspección.

## Actas y trazabilidad

Puede ver y crear **Actas de ingreso/egreso** y consultar **Trazabilidad** de las prendas del taller.

## Lo que no hace este rol

- No abre **Plantas de inventario** (consulta de stock consolidado). Los materiales se ven por MRP, solicitudes y materiales de órdenes.
- No aprueba solicitudes de material salvo que el administrador le asigne el permiso `Solicitudes.Aprobar`.
- No aprueba órdenes de producción salvo que el administrador le asigne el permiso `Ordenes.Aprobar`. Con ese permiso, el botón **Aprobar** aparece en las órdenes pendientes.
- No ve **Reingreso desde etapas** ni **Movimientos de stock**.
- No importa Excel ni administra usuarios ni plantas.
- No elimina BOM.
