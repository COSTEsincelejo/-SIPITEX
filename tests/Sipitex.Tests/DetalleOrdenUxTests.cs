using Sipitex.Application.DTOs;
using Sipitex.Application.Helpers;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Tests;

/// <summary>
/// UX del detalle de orden: línea de pasos, siguiente paso y pestañas, sin perder ninguna acción.
/// </summary>
public class DetalleOrdenUxTests
{
    private static OrderStageDto Etapa(int id, string nombre, int orden, int disponible) =>
        new(id, nombre, orden, false, ProductionStageStatus.EnProceso, null, null, null, null, null,
            disponible, 0, 0, 0, disponible, false);

    [Fact]
    public void CalcularDesdeDetalle_UsaLasUnidadesDisponiblesDeCadaEtapa()
    {
        var etapas = new[]
        {
            Etapa(1, "Trazo", 1, 0),
            Etapa(2, "Confección", 2, 0),
            Etapa(3, "Control de Calidad", 3, 4),
            Etapa(4, "Terminado", 4, 2)
        };

        var e = PasoOrden.CalcularDesdeDetalle(OrderStatus.EnProceso, OrderMaterialsStatus.ListaParaProduccion, etapas, 0);

        Assert.Equal(5, e.Paso);
        Assert.Equal(UserRoles.Instructor, e.LeTocaARol);
        Assert.Equal(4, e.EnCalidad);
        Assert.Equal(2, e.EnTerminado);
    }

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
    public void Detalle_TienePasosSiguientePasoYPestanas_YConservaTodasLasAcciones()
    {
        var vista = File.ReadAllText(FindRepoFile(Path.Combine("src", "Sipitex.Web", "Views", "Ordenes", "Detail.cshtml")));

        Assert.Contains("class=\"op-pasos\"", vista, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Siguiente paso\"", vista, StringComparison.Ordinal);
        foreach (var tab in new[] { "resumen", "materiales", "produccion", "historial" })
            Assert.Contains($"asp-route-tab=\"{tab}\"", vista, StringComparison.Ordinal);

        // Ninguna función se pierde con la reorganización.
        foreach (var accion in new[]
                 {
                     "Approve", "Edit", "Cancel", "Despachar", "AddMaterial", "ImportBomMaterials",
                     "AddStage", "AssignInstructor", "StartStage", "PauseStage", "ResumeStage", "CompleteStage",
                     "MoveStage", "RemoveStage", "ProcessUnits", "SendToNext", "PartialWithdraw",
                     "PartialInventoryIn", "SetStagePermission"
                 })
            Assert.Contains($"asp-action=\"{accion}\"", vista, StringComparison.Ordinal);
    }
}
