namespace Sipitex.Application.Authorization;

// Nombres de las policies que registramos en Program.cs
public static class AuthorizationPolicyNames
{
    // Quién puede dar de alta materiales en inventario
    public const string PuedeRegistrarMateriales = "PuedeRegistrarMateriales";
    // Quién puede aprobar solicitudes de planta de inventario
    public const string PuedeAprobarSolicitudes = "PuedeAprobarSolicitudes";
    // Quién puede correr simulación MRP
    public const string PuedeSimularMrp = "PuedeSimularMrp";
    // Quién puede crear/editar ficha técnica (BOM)
    public const string PuedeGestionarFichasTecnicas = "PuedeGestionarFichasTecnicas";
    // Quién puede crear órdenes de producción
    public const string PuedeCrearOrdenes = "PuedeCrearOrdenes";
    // Quién puede aprobar órdenes pendientes
    public const string PuedeAprobarOrdenes = "PuedeAprobarOrdenes";
    // Quién puede configurar alertas por correo
    public const string PuedeConfigurarAlertas = "PuedeConfigurarAlertas";
    // Quién puede consultar el módulo de Inventario general (stock completo)
    public const string PuedeConsultarInventario = "PuedeConsultarInventario";
}
