using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sipitex.Application.Authorization;
using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;
using Sipitex.Web.Models;

namespace Sipitex.Web.Controllers;

// Catálogo de plantasInventario (CRUD: solo Administrador) y consulta de inventario por planta.
[Authorize]
public class PlantasInventarioController : Controller
{
    private readonly IPlantaInventarioService _plantas;
    private readonly IPlantaInventarioReassignmentService _reassignment;
    private readonly IActivityLogService _activityLog;
    private readonly IInventoryService _inventory;
    private readonly ICurrentPlantaInventarioAccessor _plantaAccessor;
    private readonly IStockMovementService? _stockMovements;
    private readonly IInventarioPlantaService _consulta;
    private readonly IFichaTecnicaMaterialService? _fichasMaterial;

    public PlantasInventarioController(
        IPlantaInventarioService plantasInventario,
        IPlantaInventarioReassignmentService reassignment,
        IActivityLogService activityLog,
        IInventoryService inventory,
        ICurrentPlantaInventarioAccessor plantaAccessor,
        IStockMovementService? stockMovements = null,
        IInventarioPlantaService? inventarioPlanta = null,
        IFichaTecnicaMaterialService? fichasMaterial = null)
    {
        _plantas = plantasInventario;
        _reassignment = reassignment;
        _activityLog = activityLog;
        _inventory = inventory;
        _plantaAccessor = plantaAccessor;
        _stockMovements = stockMovements;
        _consulta = inventarioPlanta ?? new InventarioPlantaService(plantasInventario, inventory, plantaAccessor);
        _fichasMaterial = fichasMaterial;
    }

    // Pantalla única. plantaId elige una planta; sin él se ve el consolidado de todas las visibles.
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicyNames.PuedeConsultarInventario)]
    public async Task<IActionResult> Index(
        CancellationToken cancellationToken,
        int? plantaId = null,
        string? q = null,
        string? nivel = null,
        int? plantaInventarioId = null,
        string? categoria = null,
        TipoElemento? tipoElemento = null)
    {
        if (plantaId is null && plantaInventarioId is int legacyId)
            return RedirectToAction(nameof(Index), new { plantaId = legacyId, q, nivel, categoria, tipoElemento });

        var consulta = await _consulta.ConsultarAsync(
            plantaId, q, nivel, cancellationToken, categoria, tipoElemento);
        return View(MapConsulta(consulta));
    }

    // Ruta anterior de la consulta. 302 para que el marcador siga la pantalla actual.
    [HttpGet]
    [Authorize(Policy = AuthorizationPolicyNames.PuedeConsultarInventario)]
    public IActionResult Consultar(
        int? plantaInventarioId,
        string? q = null,
        string? nivel = null,
        string? categoria = null,
        TipoElemento? tipoElemento = null) =>
        RedirectToAction(nameof(Index), new { plantaId = plantaInventarioId, q, nivel, categoria, tipoElemento });

    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> Detalle(
        int id,
        string? busqueda,
        string? categoria,
        CancellationToken cancellationToken = default,
        string? nivel = null,
        string? categoriaPlantilla = null,
        TipoElemento? tipoElemento = null)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        var planta = acceso.Planta!;
        var stock = await _inventory.GetStockByPlantaDetalleAsync(id, cancellationToken);
        var nivelesPlanta = stock
            .Select(m => StockNivelHelper.Classify(m.Stock, m.MinStock))
            .ToList();
        var conteos = StockNivelHelper.Contar(nivelesPlanta);
        var filtrados = PlantaDetalleConsulta.Apply(stock, busqueda, categoria, categoriaPlantilla, tipoElemento);
        if (!string.IsNullOrWhiteSpace(nivel))
            filtrados = filtrados.Where(m => CoincideNivel(m, nivel)).ToList();

        var esAdmin = User.IsInRole(UserRoles.Administrador);
        var varias = _plantaAccessor.PlantaInventarioIds is { Count: > 1 };

        return View(new PlantaDetalleViewModel
        {
            Id = planta.Id,
            Nombre = planta.Nombre,
            Activa = planta.Activo,
            Busqueda = busqueda,
            Categoria = categoria,
            CategoriaPlantilla = string.IsNullOrWhiteSpace(categoriaPlantilla) ? null : categoriaPlantilla.Trim(),
            TipoElemento = tipoElemento,
            CategoriasPlantilla = stock
                .Select(m => m.Categoria)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Nivel = nivel,
            MostrarVolverAlCatalogo = esAdmin || varias,
            Materiales = filtrados.Select(m => new MaterialPlantaItem
            {
                Id = m.Id,
                Codigo = m.Code,
                CodigoAlmacen = m.CodigoAlmacen,
                Referencia = m.Referencia,
                Nombre = m.Name,
                Categoria = PlantaDetalleConsulta.Etiqueta(m.EnFichaTecnica),
                CategoriaPlantilla = m.Categoria,
                Subcategoria = m.Subcategoria,
                Descripcion = m.Descripcion,
                Proveedor = m.Proveedor,
                TipoElemento = m.TipoElemento,
                Unidad = m.Unit,
                UnidadMedida = UnitHelper.ToDisplay(m.Unit),
                StockActual = m.Stock,
                MinStock = m.MinStock,
                Estado = m.Status,
                UltimaEntrada = m.LastEntryDate,
                CostoAdquisicion = m.CostoAdquisicion,
                CostoPromedioPonderado = m.CostoPromedioPonderado,
                NivelStock = StockNivelHelper.Classify(m.Stock, m.MinStock)
            }).ToList(),
            TotalItems = conteos.Total,
            TotalOk = conteos.Ok,
            TotalBajo = conteos.Bajo,
            TotalCritico = conteos.Critico,
            TotalSinMinimo = conteos.SinMinimo,
            TotalSinFiltro = stock.Count,
            NombresAlerta = stock
                .Where(m => StockNivelHelper.RequiereAtencion(StockNivelHelper.Classify(m.Stock, m.MinStock)))
                .Select(m => m.Name)
                .ToList(),
            Message = TempData["Message"] as string,
            IsSuccess = TempData["IsSuccess"] as bool? ?? false
        });
    }

    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> Movimientos(
        DateOnly? desde,
        DateOnly? hasta,
        int? materialId,
        int? plantaInventarioId,
        CancellationToken cancellationToken)
    {
        if (_stockMovements is null)
            return StatusCode(StatusCodes.Status500InternalServerError);

        if (plantaInventarioId is int plantaId)
        {
            var acceso = await AutorizarPlantaAsync(plantaId, cancellationToken);
            if (acceso.Error is not null)
                return acceso.Error;
        }
        else if (!User.IsInRole(UserRoles.Administrador))
        {
            var allowed = _plantaAccessor.PlantaInventarioIds;
            if (allowed is null)
                return Forbid();
        }

        var materials = await _inventory.GetMaterialsByPlantaAsync(plantaInventarioId, cancellationToken);
        var movements = await _stockMovements.GetHistoryAsync(desde, hasta, materialId, cancellationToken);
        // El encargado solo ve movimientos de sus plantas. Sin plantas, la lista queda vacía.
        if (!User.IsInRole(UserRoles.Administrador) || plantaInventarioId is int)
        {
            var ids = materials.Select(m => m.Id).ToHashSet();
            movements = movements.Where(m => ids.Contains(m.MaterialId)).ToList();
        }

        string? plantaNombre = null;
        if (plantaInventarioId is int pid)
            plantaNombre = (await _plantas.GetByIdAsync(pid, cancellationToken))?.Nombre;

        return View("~/Views/Inventario/Movimientos.cshtml", new InventarioMovimientosViewModel
        {
            Movimientos = movements,
            Materials = materials,
            Desde = desde,
            Hasta = hasta,
            MaterialId = materialId,
            PlantaInventarioId = plantaInventarioId,
            PlantaNombre = plantaNombre
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = AuthorizationPolicyNames.PuedeRegistrarMateriales)]
    public async Task<IActionResult> AddMaterial(
        int id,
        [Bind(Prefix = "CreateMaterial")] CreateMaterialForm form,
        CancellationToken cancellationToken)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!TryGetActorUserId(out var actorId))
        {
            TempData["Message"] = "Sesión no válida.";
            TempData["IsSuccess"] = false;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        var result = await _inventory.AddMaterialAsync(
            new CreateMaterialDto(
                form.Name,
                form.Stock,
                form.Unit,
                form.Origen,
                form.CostoAdquisicion,
                id,
                form.CodigoAlmacen,
                form.Referencia,
                form.Categoria,
                form.Subcategoria,
                form.Descripcion,
                form.Proveedor,
                form.TipoElemento),
            actorId,
            cancellationToken);

        TempData["Message"] = result.Message ?? (result.Success ? "Material agregado." : "Error al agregar material.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> EditMaterial(int id, EditMaterialForm form, CancellationToken cancellationToken)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!await _inventory.MaterialPerteneceAPlantaAsync(form.MaterialId, id, cancellationToken))
            return NotFound();

        var result = await _inventory.UpdateMaterialAsync(
            new UpdateMaterialDto(
                form.MaterialId,
                form.Name,
                form.Unit,
                form.MinStock,
                form.CostoAdquisicion,
                form.CodigoAlmacen,
                form.Referencia,
                form.Categoria,
                form.Subcategoria,
                form.Descripcion,
                form.Proveedor,
                form.TipoElemento),
            cancellationToken,
            id);

        TempData["Message"] = result.Message ?? (result.Success ? "Material actualizado." : "Error al actualizar material.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> AdjustStock(int id, AdjustStockForm form, CancellationToken cancellationToken)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!TryGetActorUserId(out var actorId))
        {
            TempData["Message"] = "Sesión no válida.";
            TempData["IsSuccess"] = false;
            return RedirectToAction(nameof(Detalle), new { id });
        }

        if (!await _inventory.MaterialPerteneceAPlantaAsync(form.MaterialId, id, cancellationToken))
            return NotFound();

        var result = await _inventory.AdjustStockAsync(
            new AdjustStockDto(form.MaterialId, form.NewStock, form.Origen, form.PrecioUnitario),
            actorId,
            cancellationToken,
            id);

        TempData["Message"] = result.Message ?? (result.Success ? "Stock actualizado." : "Error al ajustar stock.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> UpdateStatus(
        int id,
        int materialId,
        MaterialStatus status,
        CancellationToken cancellationToken)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!await _inventory.MaterialPerteneceAPlantaAsync(materialId, id, cancellationToken))
            return NotFound();

        var result = await _inventory.UpdateStatusAsync(
            new UpdateMaterialStatusDto(materialId, status),
            cancellationToken,
            id);

        TempData["Message"] = result.Message ?? (result.Success ? "Estado actualizado." : "Error al actualizar estado.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> DeleteMaterial(int id, int materialId, CancellationToken cancellationToken)
    {
        var acceso = await AutorizarPlantaAsync(id, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!await _inventory.MaterialPerteneceAPlantaAsync(materialId, id, cancellationToken))
            return NotFound();

        var result = await _inventory.DeleteMaterialAsync(materialId, cancellationToken, id);
        TempData["Message"] = result.Message ?? (result.Success ? "Material eliminado." : "No se pudo eliminar.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Create(
        [Bind(Prefix = "Form")] CreatePlantaInventarioForm form,
        CancellationToken cancellationToken)
    {
        var result = await _plantas.CreateAsync(form.Nombre, cancellationToken);
        if (result.Success && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) && actorId > 0)
        {
            await _activityLog.LogAsync(
                actorId,
                "CreatePlantaInventario",
                "PlantaInventario",
                entityId: form.Nombre?.Trim(),
                details: $"Nombre={form.Nombre?.Trim()}",
                cancellationToken);
        }

        TempData["Message"] = result.Message ?? (result.Success ? "Planta de inventario creada." : "No se pudo crear la planta de inventario.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var plantaInventario = await _plantas.GetByIdAsync(id, cancellationToken);
        if (plantaInventario is null)
            return NotFound();

        return View(new EditPlantaInventarioViewModel
        {
            Id = plantaInventario.Id,
            Nombre = plantaInventario.Nombre,
            Message = TempData["Message"] as string,
            IsSuccess = TempData["IsSuccess"] as bool? ?? false
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Edit(int id, EditPlantaInventarioViewModel model, CancellationToken cancellationToken)
    {
        var result = await _plantas.UpdateAsync(id, model.Nombre, cancellationToken);
        if (result.Success && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) && actorId > 0)
        {
            await _activityLog.LogAsync(
                actorId,
                "UpdatePlantaInventario",
                "PlantaInventario",
                entityId: id.ToString(),
                details: $"Nombre={model.Nombre?.Trim()}",
                cancellationToken);
            TempData["Message"] = result.Message ?? "Planta de inventario actualizada.";
            TempData["IsSuccess"] = true;
            return RedirectToAction(nameof(Index));
        }

        model.Id = id;
        model.Message = result.Message ?? "No se pudo actualizar la plantaInventario.";
        model.IsSuccess = false;
        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var planta = await _plantas.GetByIdAsync(id, cancellationToken);
        if (planta is null)
            return NotFound();

        var deps = await _plantas.GetDependenciasAsync(id, cancellationToken);
        var destinos = (await _plantas.GetAllAsync(cancellationToken))
            .Where(p => p.Activo && p.Id != id)
            .ToList();

        return View(new DeletePlantaInventarioViewModel
        {
            Id = planta.Id,
            Nombre = planta.Nombre,
            Activo = planta.Activo,
            Materiales = deps.Materiales,
            Solicitudes = deps.Solicitudes,
            Encargados = deps.Encargados,
            StockTotal = deps.StockTotal,
            Destinos = destinos,
            DestinoId = destinos.FirstOrDefault()?.Id ?? 0,
            Message = TempData["Message"] as string
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Delete(int id, int? destinoId, CancellationToken cancellationToken)
    {
        var deps = await _plantas.GetDependenciasAsync(id, cancellationToken);
        ServiceResult result;
        string action = ActivityLogActions.DeletePlantaInventario;

        if (deps.Any)
        {
            if (destinoId is null or <= 0)
            {
                TempData["Message"] = "Seleccione una planta de inventario destino para reasignar el stock y las dependencias.";
                TempData["IsSuccess"] = false;
                return RedirectToAction(nameof(Delete), new { id });
            }

            result = await _reassignment.ReassignAndDeleteAsync(id, destinoId.Value, cancellationToken);
            action = ActivityLogActions.ReassignPlantaInventario;
        }
        else
        {
            result = await _plantas.DeleteAsync(id, cancellationToken);
        }

        if (result.Success && int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId) && actorId > 0)
        {
            await _activityLog.LogAsync(
                actorId,
                action,
                "PlantaInventario",
                entityId: id.ToString(),
                details: result.Message,
                cancellationToken);
        }

        TempData["Message"] = result.Message ?? (result.Success ? "Planta de inventario actualizada." : "No se pudo eliminar la planta de inventario.");
        TempData["IsSuccess"] = result.Success;
        return result.Success ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Delete), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Reactivar(int id, CancellationToken cancellationToken)
    {
        var result = await _plantas.ReactivateAsync(id, cancellationToken);
        if (result.Success && TryGetActorUserId(out var actorId))
        {
            await _activityLog.LogAsync(
                actorId,
                ActivityLogActions.ReactivatePlantaInventario,
                ActivityLogEntities.PlantaInventario,
                entityId: id.ToString(),
                details: result.Message,
                cancellationToken);
        }

        TempData["Message"] = result.Message ?? (result.Success
            ? "Planta de inventario reactivada."
            : "No se pudo reactivar la planta de inventario.");
        TempData["IsSuccess"] = result.Success;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> Material(int id, CancellationToken cancellationToken)
    {
        if (_fichasMaterial is null)
            return StatusCode(StatusCodes.Status500InternalServerError);

        var detalle = await _fichasMaterial.ObtenerAsync(id, cancellationToken);
        if (detalle is null)
            return NotFound();

        var acceso = await AutorizarPlantaAsync(detalle.PlantaInventarioId, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        return View(MapFicha(detalle, TempData["Message"] as string, TempData["IsSuccess"] as bool? ?? false));
    }

    // C11: traslado real entre plantas. Luego abre el acta con los dos movimientos seleccionados.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = UserRoles.Administrador)]
    public async Task<IActionResult> Trasladar(
        int materialId,
        int plantaDestinoId,
        decimal cantidad,
        string? observaciones,
        [FromServices] ITrasladoMaterialService traslados,
        CancellationToken cancellationToken)
    {
        if (!TryGetActorUserId(out var actorId))
            return Forbid();

        var result = await traslados.TrasladarAsync(
            new TrasladoMaterialDto(materialId, plantaDestinoId, cantidad, observaciones),
            actorId, UserRoles.Administrador, cancellationToken);
        TempData["Message"] = result.Message;
        TempData["IsSuccess"] = result.Success;
        if (!result.Success || result.Value is null)
            return RedirectToAction(nameof(Material), new { id = materialId });

        var t = result.Value;
        return RedirectToAction("Create", "Actas", new
        {
            origen = ActaOrigen.Stock,
            tipo = ActaTipo.Egreso,
            plantaOrigenId = t.PlantaOrigenId,
            plantaDestinoId = t.PlantaDestinoId,
            movimientos = new[] { t.SalidaMovementId, t.EntradaMovementId },
            observaciones = "Traslado entre plantas de inventario"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{UserRoles.Administrador},{UserRoles.EncargadoDeBodega}")]
    public async Task<IActionResult> GuardarFicha(MaterialFichaViewModel model, CancellationToken cancellationToken)
    {
        if (_fichasMaterial is null)
            return StatusCode(StatusCodes.Status500InternalServerError);

        var detalle = await _fichasMaterial.ObtenerAsync(model.MaterialId, cancellationToken);
        if (detalle is null)
            return NotFound();

        var acceso = await AutorizarPlantaAsync(detalle.PlantaInventarioId, cancellationToken);
        if (acceso.Error is not null)
            return acceso.Error;

        if (!TryGetActorUserId(out var actorId))
        {
            TempData["Message"] = "No se pudo identificar al usuario.";
            TempData["IsSuccess"] = false;
            return RedirectToAction(nameof(Material), new { id = model.MaterialId });
        }

        var resultado = await _fichasMaterial.GuardarAsync(new GuardarFichaTecnicaMaterialDto
        {
            MaterialId = model.MaterialId,
            DescripcionTecnica = model.DescripcionTecnica,
            TipoMaterial = model.TipoMaterial,
            Composicion = model.Composicion,
            GramajeGm2 = model.GramajeGm2,
            AnchoCm = model.AnchoCm,
            Colores = model.Colores,
            Acabados = model.Acabados,
            EspecificacionesUso = model.EspecificacionesUso,
            ProcesoFabricacion = model.ProcesoFabricacion,
            NormasCertificaciones = model.NormasCertificaciones,
            EnlaceFichaOriginal = model.EnlaceFichaOriginal,
            Observaciones = model.Observaciones
        }, actorId, cancellationToken);

        if (!resultado.Success)
        {
            var vm = MapFicha(detalle, resultado.Message, false);
            vm.DescripcionTecnica = model.DescripcionTecnica;
            vm.TipoMaterial = model.TipoMaterial;
            vm.Composicion = model.Composicion;
            vm.GramajeGm2 = model.GramajeGm2;
            vm.AnchoCm = model.AnchoCm;
            vm.Colores = model.Colores;
            vm.Acabados = model.Acabados;
            vm.EspecificacionesUso = model.EspecificacionesUso;
            vm.ProcesoFabricacion = model.ProcesoFabricacion;
            vm.NormasCertificaciones = model.NormasCertificaciones;
            vm.EnlaceFichaOriginal = model.EnlaceFichaOriginal;
            vm.Observaciones = model.Observaciones;
            foreach (var error in resultado.Errores)
                ModelState.AddModelError(string.Empty, error);
            return View(nameof(Material), vm);
        }

        TempData["Message"] = resultado.Message;
        TempData["IsSuccess"] = true;
        return RedirectToAction(nameof(Material), new { id = model.MaterialId });
    }

    private static MaterialFichaViewModel MapFicha(FichaTecnicaMaterialDetalle detalle, string? message, bool isSuccess)
    {
        var ficha = detalle.Ficha;
        return new MaterialFichaViewModel
        {
            MaterialId = detalle.MaterialId,
            PlantaId = detalle.PlantaInventarioId,
            Planta = detalle.Planta,
            Codigo = detalle.Codigo,
            CodigoAlmacen = detalle.CodigoAlmacen,
            Nombre = detalle.Nombre,
            Referencia = detalle.Referencia,
            Categoria = detalle.Categoria,
            Subcategoria = detalle.Subcategoria,
            Proveedor = detalle.Proveedor,
            TipoElemento = detalle.TipoElemento,
            Unidad = detalle.Unidad,
            TieneFicha = detalle.TieneFicha,
            DescripcionTecnica = ficha.DescripcionTecnica,
            TipoMaterial = ficha.TipoMaterial,
            Composicion = ficha.Composicion,
            GramajeGm2 = ficha.GramajeGm2,
            AnchoCm = ficha.AnchoCm,
            Colores = ficha.Colores,
            Acabados = ficha.Acabados,
            EspecificacionesUso = ficha.EspecificacionesUso,
            ProcesoFabricacion = ficha.ProcesoFabricacion,
            NormasCertificaciones = ficha.NormasCertificaciones,
            EnlaceFichaOriginal = ficha.EnlaceFichaOriginal,
            Observaciones = ficha.Observaciones,
            Message = message,
            IsSuccess = isSuccess
        };
    }

    private async Task<(IActionResult? Error, PlantaInventario? Planta)> AutorizarPlantaAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var esAdmin = User.IsInRole(UserRoles.Administrador);
        var esEncargado = User.IsInRole(UserRoles.EncargadoDeBodega);
        if (!esAdmin && !esEncargado)
            return (Forbid(), null);

        var planta = await _plantas.GetByIdAsync(id, cancellationToken);
        if (planta is null)
            return (NotFound(), null);

        // El encargado solo opera plantas de su accessor. El admin ignora la bodega activa.
        if (!esAdmin)
        {
            var allowed = _plantaAccessor.PlantaInventarioIds;
            if (allowed is null || !allowed.Contains(id))
                return (Forbid(), null);
        }

        return (null, planta);
    }

    private static bool CoincideNivel(MaterialPlantaStockDto item, string nivel)
    {
        if (InventarioConsultaFilter.EsSinCosto(nivel))
            return InventarioConsultaFilter.MaterialSinCosto(item.CostoPromedioPonderado);

        var actual = StockNivelHelper.Classify(item.Stock, item.MinStock);
        if (string.Equals(nivel, InventarioConsultaFilter.Faltantes, StringComparison.OrdinalIgnoreCase))
            return actual is StockNivel.Bajo or StockNivel.Critico;

        return Enum.TryParse<StockNivel>(nivel, ignoreCase: true, out var parsed) && actual == parsed;
    }

    private bool TryGetActorUserId(out int userId)
    {
        userId = 0;
        return int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId) && userId > 0;
    }

    private InventarioPlantaViewModel MapConsulta(InventarioPlantaConsultaDto consulta) =>
        new()
        {
            PlantaId = consulta.PlantaId,
            Plantas = consulta.Plantas,
            Materials = consulta.Materiales,
            Resumen = consulta.Resumen,
            Consolidado = consulta.Consolidado,
            Q = consulta.Q,
            Nivel = consulta.Nivel,
            Categoria = consulta.Categoria,
            TipoElemento = consulta.TipoElemento,
            Categorias = consulta.Categorias,
            TotalSinFiltro = consulta.TotalSinFiltro,
            PuedeAdministrarPlantas = User.IsInRole(UserRoles.Administrador),
            Message = TempData["Message"] as string,
            IsSuccess = TempData["IsSuccess"] as bool? ?? false
        };
}
