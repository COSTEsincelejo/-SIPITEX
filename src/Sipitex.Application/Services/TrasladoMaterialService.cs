using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;

namespace Sipitex.Application.Services;

// C11: traslado real entre plantas de inventario.
// Sale de la planta origen y entra a la planta destino en una sola operación, al mismo costo.
// En destino se usa el mismo material (mismo código de almacén, o mismo nombre y unidad);
// si no existe, se crea una copia del material en esa planta.
// Las unidades sin costo de origen siguen sin costo en destino y no diluyen el promedio.
// El acta de respaldo se diligencia después con los dos movimientos ya seleccionados.
public class TrasladoMaterialService : ITrasladoMaterialService
{
    private readonly IMaterialRepository _materials;
    private readonly IPlantaInventarioRepository _plantas;
    private readonly IStockMovementRepository _movements;
    private readonly IInsumoCostoService _costos;
    private readonly IUnitOfWork _uow;

    public TrasladoMaterialService(
        IMaterialRepository materials,
        IPlantaInventarioRepository plantas,
        IStockMovementRepository movements,
        IInsumoCostoService costos,
        IUnitOfWork uow)
    {
        _materials = materials;
        _plantas = plantas;
        _movements = movements;
        _costos = costos;
        _uow = uow;
    }

    public async Task<ServiceResult<TrasladoResultadoDto>> TrasladarAsync(
        TrasladoMaterialDto dto,
        int actorUserId,
        string actorRole,
        CancellationToken cancellationToken = default)
    {
        // Mueve stock entre plantas de distintos encargados: lo hace el Administrador.
        if (!string.Equals(actorRole, UserRoles.Administrador, StringComparison.OrdinalIgnoreCase))
            return Fail("Los traslados entre plantas los registra el Administrador.");
        if (dto.Cantidad <= 0)
            return Fail("La cantidad a trasladar debe ser mayor que cero.");

        var origen = await _materials.GetByIdAsync(dto.MaterialOrigenId, cancellationToken);
        if (origen is null)
            return Fail("Material de origen no encontrado.");
        if (origen.PlantaInventarioId == dto.PlantaDestinoId)
            return Fail("La planta destino debe ser distinta de la planta origen.");
        if (dto.Cantidad > origen.Stock)
            return Fail($"En la planta origen solo hay {origen.Stock:0.##} de «{origen.Name}».");

        var plantaDestino = await _plantas.GetByIdAsync(dto.PlantaDestinoId, cancellationToken);
        if (plantaDestino is null || !plantaDestino.Activo)
            return Fail("La planta destino no existe o está inactiva.");

        var destino = BuscarEnDestino(await _materials.GetAllAsync(cancellationToken), origen, dto.PlantaDestinoId);
        var creado = destino is null;
        if (destino is null)
        {
            destino = new Material
            {
                Code = $"mat{DateTime.UtcNow.Ticks}",
                CodigoAlmacen = origen.CodigoAlmacen,
                Referencia = origen.Referencia,
                Name = origen.Name,
                Categoria = origen.Categoria,
                Subcategoria = origen.Subcategoria,
                Descripcion = origen.Descripcion,
                Proveedor = origen.Proveedor,
                TipoElemento = origen.TipoElemento,
                Unit = origen.Unit,
                Status = origen.Status,
                PlantaInventarioId = dto.PlantaDestinoId,
                Stock = 0,
                MinStock = 0,
                CostoAdquisicion = origen.CostoAdquisicion,
                CostoPromedioPonderado = 0,
                StockSinCosto = 0
            };
            await _materials.AddAsync(destino, cancellationToken);
        }

        // Primero salen las unidades sin costo de origen; el resto viaja al costo promedio de origen.
        var sinCosto = Math.Min(dto.Cantidad, Math.Max(0, origen.StockSinCosto));
        var conCosto = dto.Cantidad - sinCosto;
        var costoOrigen = origen.CostoPromedioPonderado;

        origen.DescontarUnidadesSinCosto(dto.Cantidad);
        origen.Stock -= dto.Cantidad;

        if (conCosto > 0 && costoOrigen > 0)
            destino.CostoPromedioPonderado = _costos.CalcularNuevoCostoPromedio(
                destino.Stock, destino.CostoPromedioPonderado, conCosto, costoOrigen, destino.StockSinCosto);
        destino.StockSinCosto += costoOrigen > 0 ? sinCosto : dto.Cantidad;
        destino.Stock += dto.Cantidad;
        destino.LastEntryDate = DateOnly.FromDateTime(DateTime.Today);

        _materials.Update(origen);
        if (!creado)
            _materials.Update(destino);

        var referencia = $"Traslado {origen.PlantaInventarioId}→{dto.PlantaDestinoId}";
        var nota = string.IsNullOrWhiteSpace(dto.Observaciones) ? referencia : $"{referencia}. {dto.Observaciones.Trim()}";
        var salida = new StockMovement
        {
            MaterialId = origen.Id,
            UsuarioId = actorUserId,
            TipoMovimiento = StockMovementType.TrasladoSalida,
            Cantidad = dto.Cantidad,
            StockResultante = origen.Stock,
            Referencia = Trunc(nota, 120),
            CostoUnitario = costoOrigen > 0 ? costoOrigen : null,
            SinCosto = costoOrigen <= 0
        };
        var entrada = new StockMovement
        {
            MaterialId = destino.Id,
            Material = destino,
            UsuarioId = actorUserId,
            TipoMovimiento = StockMovementType.TrasladoEntrada,
            Cantidad = dto.Cantidad,
            StockResultante = destino.Stock,
            Referencia = Trunc(nota, 120),
            CostoUnitario = costoOrigen > 0 ? costoOrigen : null,
            SinCosto = costoOrigen <= 0
        };
        await _movements.AddRangeAsync([salida, entrada], cancellationToken);
        await _uow.SaveChangesAsync(cancellationToken);

        var mensaje = creado
            ? $"Trasladado: {dto.Cantidad:0.##} de «{origen.Name}» a {plantaDestino.Nombre} (se creó el material en esa planta). Diligencie el acta de traslado."
            : $"Trasladado: {dto.Cantidad:0.##} de «{origen.Name}» a {plantaDestino.Nombre}. Diligencie el acta de traslado.";
        return ServiceResult<TrasladoResultadoDto>.Ok(
            new TrasladoResultadoDto(salida.Id, entrada.Id, destino.Id, origen.PlantaInventarioId, dto.PlantaDestinoId, creado),
            mensaje);
    }

    // Mismo código de almacén en la planta destino; si no tiene, mismo nombre y unidad.
    internal static Material? BuscarEnDestino(IEnumerable<Material> materiales, Material origen, int plantaDestinoId)
    {
        var enDestino = materiales.Where(m => m.PlantaInventarioId == plantaDestinoId && m.Id != origen.Id).ToList();
        if (!string.IsNullOrWhiteSpace(origen.CodigoAlmacen))
        {
            var porCodigo = enDestino.FirstOrDefault(m =>
                string.Equals(m.CodigoAlmacen?.Trim(), origen.CodigoAlmacen.Trim(), StringComparison.OrdinalIgnoreCase)
                && m.Unit == origen.Unit);
            if (porCodigo is not null)
                return porCodigo;
        }

        return enDestino.FirstOrDefault(m =>
            string.Equals(m.Name.Trim(), origen.Name.Trim(), StringComparison.OrdinalIgnoreCase)
            && m.Unit == origen.Unit);
    }

    private static ServiceResult<TrasladoResultadoDto> Fail(string message) =>
        ServiceResult<TrasladoResultadoDto>.Fail(message);

    private static string Trunc(string value, int max) => value.Length <= max ? value : value[..max];
}
