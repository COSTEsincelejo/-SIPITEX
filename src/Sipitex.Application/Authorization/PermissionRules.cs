using System.Security.Claims;
using Sipitex.Domain.Entities;

namespace Sipitex.Application.Authorization;

// Quién puede hacer qué según rol + permisos extra en claims
// El admin siempre pasa; instructor puede tener permisos puntuales
public static class PermissionRules
{
    // Admin, encargadoDeBodega o instructor con permiso extendido de inventario
    public static bool PuedeRegistrarMateriales(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || user.IsInRole(UserRoles.EncargadoDeBodega)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.InventarioRegistrar));

    // Aprobar solicitudes: mismos roles base + permiso SolicitudesAprobar
    public static bool PuedeAprobarSolicitudes(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || user.IsInRole(UserRoles.EncargadoDeBodega)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.SolicitudesAprobar));

    // Simular MRP: admin, encargadoDeBodega o instructor con MrpSimular
    public static bool PuedeSimularMrp(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || user.IsInRole(UserRoles.EncargadoDeBodega)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.MrpSimular));

    // Crear/editar ficha técnica: admin, encargadoDeBodega o instructor con Mrp.GestionarFichas (gap #6).
    // Eliminar BOM: solo Administrador ([Authorize(Roles = Administrador)] en MrpController.Delete).
    public static bool PuedeGestionarFichasTecnicas(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || user.IsInRole(UserRoles.EncargadoDeBodega)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.MrpGestionarFichas));

    // Crear órdenes: Admin o Instructor con Ordenes.Crear (gap #7). EncargadoDeBodega no crea órdenes.
    public static bool PuedeCrearOrdenes(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.OrdenesCrear));

    // Aprobar órdenes (Pendiente → EnProceso): Admin o Instructor con Ordenes.Aprobar. EncargadoDeBodega no aprueba.
    public static bool PuedeAprobarOrdenes(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || (user.IsInRole(UserRoles.Instructor) && HasPermission(user, ExtendedPermissions.OrdenesAprobar));

    // Alertas: admin o cualquier rol con claim AlertasConfigurar
    public static bool PuedeConfigurarAlertas(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || HasPermission(user, ExtendedPermissions.AlertasConfigurar);

    // Inventario general: solo Admin/EncargadoDeBodega. Instructor consulta materiales vía MRP/órdenes (manual de roles).
    public static bool PuedeConsultarInventario(ClaimsPrincipal user) =>
        user.IsInRole(UserRoles.Administrador)
        || user.IsInRole(UserRoles.EncargadoDeBodega);

    // Revisa si el usuario tiene un permiso extendido en sus claims
    public static bool HasPermission(ClaimsPrincipal user, string permission) =>
        user.HasClaim(ExtendedPermissions.ClaimType, permission);
}
