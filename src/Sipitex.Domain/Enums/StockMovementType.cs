namespace Sipitex.Domain.Enums;

// Tipos de movimiento del ledger de inventario (plantaInventario)
public enum StockMovementType
{
    Entrada,              // Alta de material / ingreso inicial
    Salida,               // Entrega a producción (descuenta stock)
    Ajuste,               // Ajuste manual de existencias
    AprobacionSolicitud,  // Aprobación de solicitud (legacy o multi-ítem)
    TrasladoSalida,       // C11: sale de la planta origen hacia otra planta
    TrasladoEntrada       // C11: entra a la planta destino desde otra planta
}
