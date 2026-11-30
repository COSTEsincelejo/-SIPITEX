using Sipitex.Web.Controllers;

namespace Sipitex.Tests;

public class MenuRouteTests
{
    private static string FindRepoFile(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }

        throw new FileNotFoundException(relativePath);
    }

    [Fact]
    public void Home_MisPendientes_NoTieneAccesosFijosAFichasNiCalidad()
    {
        // El inicio "Mis pendientes" ya no es una grilla de módulos: los destinos salen de las tarjetas
        // de cada rol (PendientesService), así el Encargado de bodega nunca recibe Fichas ni Calidad.
        var home = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "Views", "Home", "Index.cshtml")));
        var layout = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "Views", "Shared", "_Layout.cshtml")));

        Assert.Contains("@model MisPendientesDto", home, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"Fichas\"", home, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"Calidad\"", home, StringComparison.Ordinal);
        Assert.Contains("Fichas y calidad solo para admin e instructor", layout, StringComparison.Ordinal);
    }

    [Fact]
    public void Layout_LinksMatchPluralPlantasInventarioControllers()
    {
        var layout = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "Views", "Shared", "_Layout.cshtml")));

        Assert.Contains("asp-controller=\"PlantasInventarioSolicitudes\"", layout, StringComparison.Ordinal);
        Assert.Contains("asp-controller=\"PlantasInventarioOrdenes\"", layout, StringComparison.Ordinal);
        Assert.Contains("Plantas de inventario", layout, StringComparison.Ordinal);
        Assert.Contains("asp-controller=\"PlantasInventario\" asp-action=\"Index\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("Inventario por bodega", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("Inventario por planta", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-action=\"Consultar\"", layout, StringComparison.Ordinal);
        Assert.Contains("asp-controller=\"Inventario\" asp-action=\"Importar\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"Inventario\" asp-action=\"Index\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"Inventario\" asp-action=\"Movimientos\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"PlantaInventarioSolicitudes\"", layout, StringComparison.Ordinal);
        Assert.DoesNotContain("asp-controller=\"PlantaInventarioOrdenes\"", layout, StringComparison.Ordinal);

        Assert.Equal("PlantasInventarioSolicitudesController", typeof(PlantasInventarioSolicitudesController).Name);
        Assert.Equal("PlantasInventarioOrdenesController", typeof(PlantasInventarioOrdenesController).Name);
    }

    [Fact]
    public void Layout_MenuAgrupadoPorTarea_ConservaTodosLosDestinos()
    {
        var layout = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "Views", "Shared", "_Layout.cshtml")));

        foreach (var grupo in new[] { "Producción", "Material y bodega", "Registros", "Resultados" })
            Assert.Contains($"<div class=\"nav-group-label\">{grupo}</div>", layout, StringComparison.Ordinal);
        Assert.Contains("Mis pendientes", layout, StringComparison.Ordinal);
        Assert.Contains("Recetas de prendas (MRP)", layout, StringComparison.Ordinal);
        Assert.Contains("Entregar material a órdenes", layout, StringComparison.Ordinal);
        Assert.Contains("Devolver sobrantes", layout, StringComparison.Ordinal);

        // Ningún módulo desaparece del menú al reagruparlo.
        foreach (var destino in new[]
                 {
                     "asp-controller=\"Ordenes\"", "asp-controller=\"Mrp\"", "asp-controller=\"Calidad\"",
                     "asp-controller=\"Fichas\"", "asp-controller=\"GruposConfeccion\"", "asp-controller=\"Consumos\"",
                     "asp-action=\"SolicitarInsumos\"", "asp-controller=\"SolicitudesMaterial\" asp-action=\"Index\"",
                     "asp-controller=\"PlantasInventario\" asp-action=\"Index\"", "asp-controller=\"PlantasInventarioSolicitudes\"",
                     "asp-controller=\"PlantasInventarioOrdenes\" asp-action=\"Index\"", "asp-action=\"Reingreso\"",
                     "asp-action=\"Movimientos\"", "asp-action=\"Importar\"", "asp-controller=\"Actas\"",
                     "asp-controller=\"Trazabilidad\"", "asp-controller=\"Costos\"", "asp-controller=\"Estadisticas\"",
                     "asp-controller=\"Reportes\"", "asp-controller=\"Alertas\"", "asp-controller=\"Auditoria\"",
                     "asp-action=\"Users\"", "asp-action=\"Profile\"", "asp-controller=\"Ayuda\""
                 })
            Assert.Contains(destino, layout, StringComparison.Ordinal);
    }

    [Fact]
    public void SiteJs_SearchUrlsUsePluralPlantasInventarioControllers()
    {
        var js = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "wwwroot", "js", "buscador-global.js")));
        var sitio = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "wwwroot", "js", "site.js")));
        var servicio = File.ReadAllText(FindRepoFile(Path.Combine(
            "src", "Sipitex.Infrastructure", "Search", "BuscadorSugerenciasService.cs")));
        var catalogo = File.ReadAllText(FindRepoFile(Path.Combine(
            "src", "Sipitex.Application", "Search", "BuscadorCatalogo.cs")));

        Assert.Contains("/Buscar/Sugerencias", js, StringComparison.Ordinal);
        Assert.DoesNotContain("'/Inventario'", js, StringComparison.Ordinal);
        Assert.DoesNotContain("'/Inventario/Movimientos'", js, StringComparison.Ordinal);
        Assert.DoesNotContain("'/PlantaInventarioSolicitudes'", js, StringComparison.Ordinal);
        Assert.DoesNotContain("'/PlantaInventarioOrdenes'", js, StringComparison.Ordinal);
        Assert.DoesNotContain("'/Inventario'", sitio, StringComparison.Ordinal);
        Assert.Contains("\"/PlantasInventarioSolicitudes\"", catalogo, StringComparison.Ordinal);
        Assert.Contains("\"/PlantasInventarioOrdenes\"", catalogo, StringComparison.Ordinal);
        Assert.Contains("\"/PlantasInventario/Movimientos\"", catalogo, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/Inventario\"", catalogo, StringComparison.Ordinal);

        Assert.Contains("\"/PlantasInventarioSolicitudes\"", servicio, StringComparison.Ordinal);
        Assert.Contains("\"/PlantasInventarioOrdenes", servicio, StringComparison.Ordinal);
        Assert.Contains("\"/PlantasInventario/Movimientos\"", servicio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/Inventario\"", servicio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/Inventario/Movimientos\"", servicio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/PlantaInventarioSolicitudes\"", servicio, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/PlantaInventarioOrdenes\"", servicio, StringComparison.Ordinal);
    }
}
