# Manual del administrador

SIPITEX para el rol Administrador. El menú de inventario es **Plantas de inventario**. No hay una sección aparte llamada Inventario: `/Inventario` redirige a esa pantalla. Importar inventario queda en Operación y solo lo ve este rol.

## Inicio: Mis pendientes

Al entrar, la pantalla **Mis pendientes** muestra tarjetas con lo que le toca: órdenes por aprobar y materiales en nivel crítico, cada una con su botón. Las tarjetas punteadas muestran lo que espera de otro rol (por ejemplo, órdenes aprobadas que esperan material de la bodega). Debajo, **Órdenes en curso** dice en qué paso va cada orden y a quién le toca.

## Plantas de inventario

1. Abra **Plantas de inventario**.
2. Elija una planta o deje **Todas las plantas** y pulse **Ver**.
3. El resumen muestra Insumos, OK, Bajo, Crítico y Sin mínimo.
4. Busque por nombre, código de almacén o referencia.
5. Filtre por categoría, por tipo de elemento (Consumible o Devolutivo) y por nivel. **Sin costo** deja los materiales cuyo promedio sigue en cero.
6. Cada fila muestra código de almacén, referencia, categoría, subcategoría y tipo. **Ficha** abre la ficha técnica del material.
7. **Administrar plantas** crea, renombra, desactiva o reactiva plantas. Planta de Inventario 1 no se elimina.

Los niveles son: OK (hay stock y llega al mínimo), Bajo (hay stock pero no llega al mínimo), Crítico (hay mínimo y no hay existencias) y Sin mínimo definido (no es una falta). El correo de alerta nombra el material con código de almacén, referencia, categoría y tipo.

## Cómo importar inventario desde Excel

Respalde la base antes de confirmar. El procedimiento está en [BACKUP.md](BACKUP.md), sección «Antes de importar inventario». La confirmación no se deshace desde la pantalla.

1. Abra **Importar inventario**.
2. Elija un `.xlsx` de hasta 5 MB. La hoja de materiales se llama `Inventario_Materiales`.
3. Columnas obligatorias: nombre, cantidad, unidad y ubicación. Si vienen, también se leen código de almacén, referencia, categoría, subcategoría, descripción, proveedor, tipo de elemento, stock mínimo y costo unitario (también «precio» o «valor unitario»).
4. Simule. Revise válidas, omitidas y advertencias. Material en proceso y producto terminado se omiten: se registran por órdenes y trazabilidad. Un duplicado en el archivo (mismo código, nombre y planta) se omite e indica las dos filas.
5. Tipo consumible o devolutivo; vacío queda Consumible. Caja y libra son unidades. `65,4` se guarda como 65.4. El mínimo vacío queda en 0.
6. Confirme. Con costo unitario mayor que cero, la entrada es una compra y el promedio no se diluye con stock anterior en cero. Costo vacío o cero deja el material en **Sin costo**.
7. La hoja opcional `Fichas_Tecnicas` se asocia solo si el código de almacén coincide con un único material. Si no, la advertencia es: `ficha sin material único: completar a mano`.

## Ficha técnica de material

No es la receta de la prenda (BOM). Esa receta se arma en MRP.

1. En **Plantas de inventario**, localice el material y pulse **Ficha**.
2. La cabecera muestra código interno, código de almacén, referencia, categoría, subcategoría, tipo de elemento, proveedor, unidad y planta.
3. Complete descripción técnica, tipo de material, composición, gramaje, ancho, colores, acabados, uso, proceso, normas y el enlace al documento original.
4. Guarde. Si el Excel no pudo asociar la ficha, escríbala aquí en el material correcto.

## Solicitudes, consumo y costeo

- **Solicitar insumos** pide una descripción libre y la planta de inventario destino. No exige el código de almacén.
- En **Solicitudes de materiales**, al resolver un pedido el material se elige por nombre, código de almacén, referencia, categoría y tipo.
- **Entregar material a órdenes** entrega lo pedido por la orden y muestra esos mismos datos bajo el nombre.
- **Consumo de materiales** registra la cantidad usada, hasta lo entregado menos lo ya consumido y lo reingresado. El costo unitario queda congelado con el promedio de ese momento. La lista muestra código de almacén, referencia, categoría y tipo.
- **Devolver sobrantes** devuelve el sobrante de material a la planta. Solo ofrece materiales de la orden y muestra entregado, consumido, reingresado y disponible. También se puede reingresar material de una orden finalizada o cancelada. El producto terminado sigue en unidades enteras de la etapa. El instructor no ve esta pantalla.
- **Costeo de prendas** suma solo materiales, al costo con el que salieron de bodega: el de la entrega a la orden o el de una solicitud aprobada ligada a la orden. El costo por prenda se divide entre las unidades recibidas en bodega; mientras no haya, se estima sobre la meta. Si falta un costo, muestra «costo incompleto» en lugar del total.
- La **tarifa de referencia** (COP/hora) se edita en Costeo. Alimenta el bloque «Referencia con mano de obra» (horas de grupos × tarifa), que es informativo y no cambia el costo oficial.
- **Traslados entre plantas**: en la ficha de un material (Plantas de inventario → material → Ficha técnica), el bloque **Trasladar a otra planta** saca la cantidad de esta planta y la ingresa en la planta destino al mismo costo. Si el material no existe allá (mismo código de almacén, o mismo nombre y unidad), se crea. Después se abre el acta de traslado con los dos movimientos ya marcados para firmar.

## Usuarios y correo

Cree usuarios en **Usuarios**. El encargado de bodega necesita al menos una planta de inventario. En producción `Seed__DemoUsers` queda en `false`, `ADMIN_SEED_PASSWORD` se define en el panel (no en git) y el correo sale por Brevo. El detalle está en el README, sección Producción.
