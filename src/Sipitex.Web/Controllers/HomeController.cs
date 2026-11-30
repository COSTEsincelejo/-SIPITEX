using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sipitex.Application.Authorization;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Web.Logging;
using Sipitex.Web.Models;

namespace Sipitex.Web.Controllers;

// Página de inicio ("Mis pendientes") y la vista genérica de error
public class HomeController : Controller
{
    private readonly IPendientesService _pendientes;
    private readonly ICurrentPlantaInventarioAccessor _plantaAccessor;

    public HomeController(IPendientesService pendientes, ICurrentPlantaInventarioAccessor plantaAccessor)
    {
        _pendientes = pendientes;
        _plantaAccessor = plantaAccessor;
    }

    // Inicio: lo que le toca al usuario según su rol y lo que espera de otros
    [Authorize]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        ViewData["Title"] = "Mis pendientes";
        ViewData["Breadcrumb"] = "SIPITEX / Mis pendientes";
        var (userId, role, name) = CurrentViewer();
        // Encargado de bodega: solo sus plantas. Administrador: todas (null).
        IReadOnlyList<int>? plantaIds = User.IsInRole(UserRoles.EncargadoDeBodega) && !User.IsInRole(UserRoles.Administrador)
            ? _plantaAccessor.PlantaInventarioIds ?? []
            : null;
        var pendientes = await _pendientes.GetAsync(
            userId, role, name, plantaIds, PermissionRules.PuedeAprobarOrdenes(User), cancellationToken);
        return View(pendientes);
    }

    private (int? UserId, string? Role, string? Name) CurrentViewer()
    {
        int? userId = null;
        if (int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id > 0)
            userId = id;

        return (userId, User.FindFirstValue(ClaimTypes.Role), User.FindFirstValue(ClaimTypes.Name));
    }

    // La plantilla en inglés no es la política. La vigente está en Privacidad.
    [AllowAnonymous]
    public IActionResult Privacy() => RedirectToAction("Index", "Privacidad");

    // Sin caché para que el error muestre el código de esta petición
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
            CodigoError = HttpContext.Items[CodigoCorrelacion.Clave] as string
        });
    }
}
