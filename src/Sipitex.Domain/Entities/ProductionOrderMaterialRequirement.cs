using Sipitex.Domain.Enums;

namespace Sipitex.Domain.Entities;

// Material/insumo opcional asociado a una orden de producción (seleccionado del inventario)
public class ProductionOrderMaterialRequirement
{
    public int Id { get; set; }

    public int ProductionOrderId { get; set; }
    public ProductionOrder ProductionOrder { get; set; } = null!;

    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;

    // Cantidad que la orden necesita que plantaInventario entregue
    public decimal QuantityRequired { get; set; }

    // Acumulado realmente entregado por plantaInventario (nunca > QuantityRequired)
    public decimal QuantityDelivered { get; set; }

    // Sobrante devuelto a la planta. Resta del disponible junto con lo consumido.
    public decimal QuantityReentered { get; set; }

    // C12: costo unitario promedio de lo entregado en esta línea (promedio ponderado de cada entrega).
    // El consumo de la orden toma este costo; null en líneas entregadas antes de este cambio.
    public decimal? CostoUnitarioEntrega { get; set; }

    // Unidad congelada al asociar (reutiliza MaterialUnit del inventario)
    public MaterialUnit Unit { get; set; }

    public string? Observations { get; set; }

    public decimal QuantityPending => Math.Max(0, QuantityRequired - QuantityDelivered);

    public bool IsFullyDelivered => QuantityDelivered >= QuantityRequired;
}
