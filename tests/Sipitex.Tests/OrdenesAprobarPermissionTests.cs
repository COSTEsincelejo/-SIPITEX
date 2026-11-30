using System.Security.Claims;
using Sipitex.Application.Authorization;
using Sipitex.Domain.Entities;

namespace Sipitex.Tests;

/// <summary>
/// C15: el Instructor con Ordenes.Aprobar puede aprobar órdenes pendientes; sin el permiso, no.
/// </summary>
public class OrdenesAprobarPermissionTests
{
    private static ClaimsPrincipal CreatePrincipal(string role, params string[] permissions)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, "42"),
            new(ClaimTypes.Name, "Usuario Test"),
            new(ClaimTypes.Role, role)
        };
        foreach (var permission in permissions)
            claims.Add(new Claim(ExtendedPermissions.ClaimType, permission));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "Test"));
    }

    [Fact]
    public void PuedeAprobarOrdenes_Administrador_IsAllowedWithoutClaim()
    {
        Assert.True(PermissionRules.PuedeAprobarOrdenes(CreatePrincipal(UserRoles.Administrador)));
    }

    [Fact]
    public void PuedeAprobarOrdenes_InstructorWithClaim_IsAllowed()
    {
        Assert.True(PermissionRules.PuedeAprobarOrdenes(
            CreatePrincipal(UserRoles.Instructor, ExtendedPermissions.OrdenesAprobar)));
    }

    [Fact]
    public void PuedeAprobarOrdenes_InstructorWithoutClaim_IsDenied()
    {
        Assert.False(PermissionRules.PuedeAprobarOrdenes(CreatePrincipal(UserRoles.Instructor)));
    }

    [Fact]
    public void PuedeAprobarOrdenes_InstructorWithOnlyCrear_IsDenied()
    {
        Assert.False(PermissionRules.PuedeAprobarOrdenes(
            CreatePrincipal(UserRoles.Instructor, ExtendedPermissions.OrdenesCrear)));
    }

    [Fact]
    public void PuedeAprobarOrdenes_EncargadoDeBodega_IsDeniedEvenWithClaim()
    {
        Assert.False(PermissionRules.PuedeAprobarOrdenes(
            CreatePrincipal(UserRoles.EncargadoDeBodega, ExtendedPermissions.OrdenesAprobar)));
    }

    [Fact]
    public void ExtendedPermissions_Catalog_IncludesOrdenesAprobar()
    {
        Assert.Contains(ExtendedPermissions.OrdenesAprobar, ExtendedPermissions.All);
        Assert.Contains(ExtendedPermissions.Catalog, c => c.Key == ExtendedPermissions.OrdenesAprobar);
        Assert.Contains(ExtendedPermissions.OrdenesAprobar, ExtendedPermissions.Parse("Ordenes.Aprobar"));
    }
}
