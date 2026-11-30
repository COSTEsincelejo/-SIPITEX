namespace Sipitex.Application.DTOs;

/// <summary>Pantalla de inicio "Mis pendientes": lo que le toca al usuario y lo que espera de otros.</summary>
public record MisPendientesDto(
    IReadOnlyList<PendienteDto> Tarjetas,
    IReadOnlyList<OrdenEnCursoDto> Ordenes)
{
    public int TotalAcciones => Tarjetas.Count(t => !t.EsEspera);
}

/// <param name="Numero">Lo que se muestra grande: una cantidad o un número de orden.</param>
/// <param name="Controlador">Destino del botón (MVC). Null en tarjetas de espera.</param>
/// <param name="Ruta">Valores de ruta del destino (id, orderId, nivel…).</param>
/// <param name="EsperaA">Rol del que se espera algo, en tarjetas de espera.</param>
public record PendienteDto(
    string Numero,
    string Titulo,
    string Detalle,
    string? Boton = null,
    string? Controlador = null,
    string? Metodo = null,
    IReadOnlyDictionary<string, string>? Ruta = null,
    bool EsEspera = false,
    string? EsperaA = null);

/// <param name="Paso">Paso que falta (1–7) según <see cref="Helpers.PasoOrden"/>.</param>
/// <param name="EsTuya">El paso pendiente le toca al rol que está viendo.</param>
public record OrdenEnCursoDto(
    int Id,
    string Numero,
    string Producto,
    int Paso,
    string NombrePaso,
    string? LeTocaARol,
    bool EsTuya);
