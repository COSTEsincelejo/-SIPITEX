using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore; // EF Core (PostgreSQL en runtime; SQLite en tests)
using Sipitex.Application.Interfaces.Services;
using Sipitex.Domain.Entities; // Las entidades del dominio que mapeo a tablas
using Sipitex.Domain.Enums;

namespace Sipitex.Infrastructure.Persistence;

// El DbContext de EF Core — mapeo a PostgreSQL (y SQLite en pruebas unitarias)
public class SipitexDbContext : DbContext, IDataProtectionKeyContext
{
    private readonly ICurrentPlantaInventarioAccessor _plantaAccessor;

    // Tests / tools sin accessor: sin restricción de planta de inventario.
    public SipitexDbContext(DbContextOptions<SipitexDbContext> options)
        : this(options, NullCurrentPlantaInventarioAccessor.Instance)
    {
    }

    public SipitexDbContext(DbContextOptions<SipitexDbContext> options, ICurrentPlantaInventarioAccessor plantaAccessor)
        : base(options)
    {
        _plantaAccessor = plantaAccessor;
    }

    // EF Core parametriza estas propiedades en el query filter en cada consulta.
    // RestrictToAssignedPlantasInventario = false (PlantaInventarioIds null) → Admin/Instructor/seed, sin filtro.
    // RestrictToAssignedPlantasInventario = true + CurrentPlantaInventarioIds vacío → encargadoDeBodega sin asignaciones (0 filas).
    public bool RestrictToAssignedPlantasInventario => _plantaAccessor.PlantaInventarioIds is not null;
    public int[] CurrentPlantaInventarioIds => _plantaAccessor.PlantaInventarioIds?.ToArray() ?? [];

    // Cada DbSet = una tabla en la BD
    public DbSet<Material> Materials => Set<Material>(); // Inventario de telas, hilos, etc.
    public DbSet<NumeracionDocumento> NumeracionesDocumento => Set<NumeracionDocumento>(); // Correlativos OP-xxx
    public DbSet<FichaTecnicaMaterial> FichasTecnicasMaterial => Set<FichaTecnicaMaterial>(); // Ficha técnica del material, no de la prenda
    public DbSet<PlantaInventario> PlantasInventario => Set<PlantaInventario>(); // PlantaInventario 1 / PlantaInventario 2 (catálogo compartido)
    public DbSet<UserPlantaInventario> UserPlantasInventario => Set<UserPlantaInventario>(); // M2M encargadoDeBodega ↔ plantaInventario
    public DbSet<BomProduct> BomProducts => Set<BomProduct>(); // Cabecera de ficha técnica (producto)
    public DbSet<BomProductInstructor> BomProductInstructors => Set<BomProductInstructor>(); // M2M ficha técnica ↔ instructor
    public DbSet<BomProductTalla> BomProductTallas => Set<BomProductTalla>(); // Tallas de ficha técnica (Fase A)
    public DbSet<BomProductPieza> BomProductPiezas => Set<BomProductPieza>(); // Piezas del patrón (Fase B)
    public DbSet<BomProductMedida> BomProductMedidas => Set<BomProductMedida>(); // Filas de medidas (Fase B)
    public DbSet<BomProductMedidaValor> BomProductMedidaValores => Set<BomProductMedidaValor>(); // Valor por talla (Fase B)
    public DbSet<BomItem> BomItems => Set<BomItem>(); // Lista de materiales por prenda (BOM)
    public DbSet<ProductionOrder> ProductionOrders => Set<ProductionOrder>(); // Órdenes OP-xxx
    public DbSet<ProductionOrderBomSnapshot> ProductionOrderBomSnapshots => Set<ProductionOrderBomSnapshot>(); // Receta congelada por orden
    public DbSet<MaterialRequest> MaterialRequests => Set<MaterialRequest>(); // Solicitudes de salida de planta de inventario
    public DbSet<Ficha> Fichas => Set<Ficha>(); // Fichas de proceso (trazo, corte, confección...)
    public DbSet<FichaInstructor> FichaInstructors => Set<FichaInstructor>(); // M2M ficha ↔ instructor
    public DbSet<QualityRecord> QualityRecords => Set<QualityRecord>(); // Inspecciones de calidad
    public DbSet<FunctionalRequirement> FunctionalRequirements => Set<FunctionalRequirement>(); // RF del proyecto
    public DbSet<NonFunctionalRequirement> NonFunctionalRequirements => Set<NonFunctionalRequirement>(); // RNF del proyecto
    public DbSet<User> Users => Set<User>(); // Usuarios del sistema con roles
    public DbSet<AceptacionTratamiento> AceptacionesTratamiento => Set<AceptacionTratamiento>();
    public DbSet<ProductionSession> ProductionSessions => Set<ProductionSession>(); // Registro diario de producción
    public DbSet<AlertPreference> AlertPreferences => Set<AlertPreference>(); // Qué alertas quiere cada usuario
    public DbSet<AlertDelivery> AlertDeliveries => Set<AlertDelivery>(); // Historial de alertas enviadas
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>(); // Tokens para recuperar contraseña
    public DbSet<SolicitudMaterial> SolicitudesMaterial => Set<SolicitudMaterial>(); // Solicitudes multi-ítem ligadas a Ficha
    public DbSet<DetalleSolicitudMaterial> DetallesSolicitudMaterial => Set<DetalleSolicitudMaterial>(); // Ítems de SolicitudMaterial
    public DbSet<EntregaMaterial> EntregasMaterial => Set<EntregaMaterial>(); // Entrega 1:1 de una solicitud resuelta
    public DbSet<ProductionOrderMaterialRequirement> ProductionOrderMaterialRequirements => Set<ProductionOrderMaterialRequirement>(); // Materiales opcionales por orden
    public DbSet<ProductFlowTemplate> ProductFlowTemplates => Set<ProductFlowTemplate>();
    public DbSet<ProductFlowStageTemplate> ProductFlowStageTemplates => Set<ProductFlowStageTemplate>();
    public DbSet<ProductionOrderStage> ProductionOrderStages => Set<ProductionOrderStage>();
    public DbSet<ProductionOrderStageMovement> ProductionOrderStageMovements => Set<ProductionOrderStageMovement>();
    public DbSet<ProductionOrderHistoryEntry> ProductionOrderHistoryEntries => Set<ProductionOrderHistoryEntry>();
    public DbSet<FinishedGoodStock> FinishedGoodStocks => Set<FinishedGoodStock>();
    public DbSet<FinishedGoodMovement> FinishedGoodMovements => Set<FinishedGoodMovement>();
    public DbSet<InstructorStagePermission> InstructorStagePermissions => Set<InstructorStagePermission>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<OrderChangeLog> OrderChangeLogs => Set<OrderChangeLog>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>(); // Auditoría global transversal
    public DbSet<ConsumoMaterial> ConsumosMaterial => Set<ConsumoMaterial>();
    public DbSet<GrupoConfeccion> GruposConfeccion => Set<GrupoConfeccion>();
    public DbSet<ActaMovimiento> ActasMovimiento => Set<ActaMovimiento>();
    public DbSet<ActaMovimientoDetalle> ActasMovimientoDetalle => Set<ActaMovimientoDetalle>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<PrendaTrazable> PrendasTrazables => Set<PrendaTrazable>();
    public DbSet<UserProfilePhoto> UserProfilePhotos => Set<UserProfilePhoto>();
    public DbSet<EmailOutboxMessage> EmailOutboxMessages => Set<EmailOutboxMessage>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AvanzarRowVersionMaterial();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        AvanzarRowVersionMaterial();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    // El token no lo genera la base: lo subimos en cada modificación para que el WHERE
    // de concurrencia compare el valor leído y escriba el siguiente.
    private void AvanzarRowVersionMaterial()
    {
        foreach (var entry in ChangeTracker.Entries<Material>())
        {
            if (entry.State != EntityState.Modified)
                continue;

            var version = entry.Property(m => m.RowVersion);
            version.CurrentValue = version.OriginalValue + 1;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveColumnType("timestamp with time zone");
        configurationBuilder.Properties<DateTime?>().HaveColumnType("timestamp with time zone");
    }

    // Acá configuro EF Core para cada entidad (claves, longitudes, relaciones...)
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // --- PlantaInventario (PlantaInventario 1 / PlantaInventario 2; seed fijo de catálogo) ---
        modelBuilder.Entity<PlantaInventario>(e =>
        {
            e.HasKey(b => b.Id);
            e.Property(b => b.Nombre).HasMaxLength(80).IsRequired();
            e.Property(b => b.Activo).HasDefaultValue(true);
            e.HasData(
                new PlantaInventario { Id = 1, Nombre = "Planta de Inventario 1", Activo = true },
                new PlantaInventario { Id = 2, Nombre = "Planta de Inventario 2", Activo = true });
        });

        // --- Material ---
        modelBuilder.Entity<Material>(e =>
        {
            e.HasKey(m => m.Id); // PK autoincremental
            e.Property(m => m.Name).HasMaxLength(120).IsRequired(); // Nombre del material, obligatorio
            e.Property(m => m.Code).HasMaxLength(40).IsRequired(); // Código interno autogenerado (mat1, mat2...)
            e.HasIndex(m => m.Code).IsUnique(); // Sigue siendo único; CodigoAlmacen no lo reemplaza
            e.Property(m => m.CodigoAlmacen).HasMaxLength(Material.CodigoAlmacenMaxLength);
            e.Property(m => m.Referencia).HasMaxLength(Material.ReferenciaMaxLength);
            e.Property(m => m.Categoria).HasMaxLength(Material.CategoriaMaxLength);
            e.Property(m => m.Subcategoria).HasMaxLength(Material.SubcategoriaMaxLength);
            e.Property(m => m.Descripcion).HasMaxLength(Material.DescripcionMaxLength);
            e.Property(m => m.Proveedor).HasMaxLength(Material.ProveedorMaxLength);
            e.Property(m => m.TipoElemento).HasDefaultValue(TipoElemento.Consumible);
            // Índice no único: el mismo número de almacén puede repetirse entre materiales.
            e.HasIndex(m => m.CodigoAlmacen);
            // Precision 18,2 porque stock puede tener decimales (metros de tela, etc.)
            e.Property(m => m.Stock).HasPrecision(18, 2);
            // Cada UPDATE compara este valor con el que se leyó. SaveChanges lo incrementa.
            // ValueGeneratedNever: el token lo escribe la aplicación. Si quedara OnAdd por el
            // default 0, EF podría omitirlo del WHERE y dos guardados se pisarían.
            e.Property(m => m.RowVersion).IsConcurrencyToken().HasDefaultValue(0L).ValueGeneratedNever();
            e.Property(m => m.MinStock).HasPrecision(18, 2);
            e.Property(m => m.StockSinCosto).HasPrecision(18, 2);
            e.Property(m => m.CostoAdquisicion).HasPrecision(18, 4);
            e.Property(m => m.CostoPromedioPonderado).HasPrecision(18, 4);
            e.HasOne(m => m.PlantaInventario)
                .WithMany(b => b.Materiales)
                .HasForeignKey(m => m.PlantaInventarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(m => m.PlantaInventarioId);
            // EncargadoDeBodega: IN (plantasInventario asignadas). Restrict=false = Admin/Instructor/seed (sin filtro).
            e.HasQueryFilter(m => !RestrictToAssignedPlantasInventario || CurrentPlantaInventarioIds.Contains(m.PlantaInventarioId));
        });

        // Un registro por tipo de documento. La fila de órdenes se inserta en la migración
        // y se avanza con UPDATE ... RETURNING (ver ProductionOrderRepository).
        modelBuilder.Entity<NumeracionDocumento>(e =>
        {
            e.HasKey(n => n.Codigo);
            e.Property(n => n.Codigo).HasMaxLength(40);
            e.Property(n => n.Siguiente).IsRequired();
        });

        // Ficha técnica del material (1 a 1). No es BomProduct.
        modelBuilder.Entity<FichaTecnicaMaterial>(e =>
        {
            e.ToTable("FichasTecnicasMaterial");
            e.HasKey(f => f.Id);
            e.Property(f => f.DescripcionTecnica).HasMaxLength(FichaTecnicaMaterial.DescripcionTecnicaMaxLength);
            e.Property(f => f.TipoMaterial).HasMaxLength(FichaTecnicaMaterial.TipoMaterialMaxLength);
            e.Property(f => f.Composicion).HasMaxLength(FichaTecnicaMaterial.ComposicionMaxLength);
            e.Property(f => f.Colores).HasMaxLength(FichaTecnicaMaterial.ColoresMaxLength);
            e.Property(f => f.Acabados).HasMaxLength(FichaTecnicaMaterial.AcabadosMaxLength);
            e.Property(f => f.EspecificacionesUso).HasMaxLength(FichaTecnicaMaterial.EspecificacionesUsoMaxLength);
            e.Property(f => f.ProcesoFabricacion).HasMaxLength(FichaTecnicaMaterial.ProcesoFabricacionMaxLength);
            e.Property(f => f.NormasCertificaciones).HasMaxLength(FichaTecnicaMaterial.NormasCertificacionesMaxLength);
            e.Property(f => f.EnlaceFichaOriginal).HasMaxLength(FichaTecnicaMaterial.EnlaceFichaOriginalMaxLength);
            e.Property(f => f.Observaciones).HasMaxLength(FichaTecnicaMaterial.ObservacionesMaxLength);
            e.Property(f => f.GramajeGm2).HasPrecision(18, 2);
            e.Property(f => f.AnchoCm).HasPrecision(18, 2);
            e.HasOne(f => f.Material)
                .WithOne(m => m.FichaTecnica)
                .HasForeignKey<FichaTecnicaMaterial>(f => f.MaterialId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(f => f.MaterialId).IsUnique();
            e.HasQueryFilter(f => !RestrictToAssignedPlantasInventario
                || CurrentPlantaInventarioIds.Contains(f.Material.PlantaInventarioId));
        });

        // Cabecera de ficha técnica (producto)
        modelBuilder.Entity<BomProduct>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.ProductName).HasMaxLength(80).IsRequired();
            e.HasIndex(p => p.ProductName).IsUnique();
            e.Property(p => p.Codigo).HasMaxLength(40).IsRequired();
            e.HasIndex(p => p.Codigo).IsUnique();
            e.Property(p => p.Notes).HasMaxLength(500);
            // Fase A — metadatos opcionales
            e.Property(p => p.Referencia).HasMaxLength(40);
            e.Property(p => p.Linea).HasMaxLength(80);
            e.Property(p => p.TallaInicial).HasMaxLength(40);
            e.Property(p => p.TipoEmpaque).HasMaxLength(80);
            e.Property(p => p.DescripcionPrenda).HasMaxLength(4000);
            e.Property(p => p.Disenador).HasMaxLength(120);
            e.Property(p => p.Patronista).HasMaxLength(120);
            e.Property(p => p.Digitacion).HasMaxLength(120);
        });

        // --- BomProductInstructor (M2M ficha técnica ↔ instructor) ---
        modelBuilder.Entity<BomProductInstructor>(e =>
        {
            e.HasKey(x => new { x.BomProductId, x.UserId });
            e.HasOne(x => x.BomProduct)
                .WithMany(p => p.Instructors)
                .HasForeignKey(x => x.BomProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId);
        });

        // --- BomProductTalla (Fase A: tallas de la ficha técnica) ---
        modelBuilder.Entity<BomProductTalla>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Nombre).HasMaxLength(40).IsRequired();
            e.HasOne(t => t.BomProduct)
                .WithMany(p => p.Tallas)
                .HasForeignKey(t => t.BomProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(t => t.BomProductId);
            e.HasIndex(t => new { t.BomProductId, t.Orden });
        });

        // --- BomProductPieza (Fase B) ---
        modelBuilder.Entity<BomProductPieza>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Nombre).HasMaxLength(120).IsRequired();
            e.Property(p => p.Tela).HasMaxLength(80).IsRequired();
            e.HasOne(p => p.BomProduct)
                .WithMany(p => p.Piezas)
                .HasForeignKey(p => p.BomProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => p.BomProductId);
            e.HasIndex(p => new { p.BomProductId, p.Orden });
        });

        // --- BomProductMedida (Fase B) ---
        modelBuilder.Entity<BomProductMedida>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(30);
            e.Property(m => m.Codigo).HasMaxLength(10).IsRequired();
            e.Property(m => m.Descripcion).HasMaxLength(200).IsRequired();
            e.Property(m => m.Tolerancia).HasMaxLength(40);
            e.Property(m => m.ComoMedir).HasMaxLength(2000);
            e.HasOne(m => m.BomProduct)
                .WithMany(p => p.Medidas)
                .HasForeignKey(m => m.BomProductId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(m => m.BomProductId);
            e.HasIndex(m => new { m.BomProductId, m.Tipo, m.Orden });
        });

        // --- BomProductMedidaValor (Fase B: valor por talla) ---
        // Cascade desde Medida y desde Talla: al quitar una talla se borran sus valores
        // (documentado en PR Fase B; evita huérfanos silenciosos).
        modelBuilder.Entity<BomProductMedidaValor>(e =>
        {
            e.HasKey(v => v.Id);
            e.Property(v => v.Valor).HasPrecision(18, 2);
            e.HasOne(v => v.Medida)
                .WithMany(m => m.Valores)
                .HasForeignKey(v => v.BomProductMedidaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(v => v.Talla)
                .WithMany(t => t.MedidaValores)
                .HasForeignKey(v => v.BomProductTallaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(v => new { v.BomProductMedidaId, v.BomProductTallaId }).IsUnique();
            e.HasIndex(v => v.BomProductTallaId);
        });

        // BOM = lista de materiales por prenda (Bill of Materials)
        modelBuilder.Entity<BomItem>(e =>
        {
            e.HasKey(b => b.Id); // PK del ítem BOM
            e.Property(b => b.ProductName).HasMaxLength(80).IsRequired(); // Denormalizado desde BomProduct
            e.Property(b => b.QuantityPerUnit).HasPrecision(18, 2); // Cuánto material gasta una unidad
            e.HasOne(b => b.BomProduct)
                .WithMany(p => p.Items)
                .HasForeignKey(b => b.BomProductId)
                .OnDelete(DeleteBehavior.Cascade);
            // Relación: cada BomItem apunta a un Material
            e.HasOne(b => b.Material).WithMany(m => m.BomItems).HasForeignKey(b => b.MaterialId);
            e.HasIndex(b => b.BomProductId);
        });

        // --- ProductionOrder ---
        modelBuilder.Entity<ProductionOrder>(e =>
        {
            e.HasKey(o => o.Id); // PK de la orden
            e.Property(o => o.OrderNumber).HasMaxLength(20).IsRequired(); // OP-001, OP-002...
            e.Property(o => o.ProductName).HasMaxLength(80).IsRequired(); // Qué prenda se fabrica
            e.Property(o => o.ClientName).HasMaxLength(120);
            // Que no se repita el número de orden
            e.HasIndex(o => o.OrderNumber).IsUnique();
            e.Property(o => o.MaterialsStatus).HasConversion<string>().HasMaxLength(40);
            e.Property(o => o.EstadoProducto).HasConversion<string>().HasMaxLength(40);
            e.HasOne(o => o.CurrentStage)
                .WithMany()
                .HasForeignKey(o => o.CurrentStageId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Materiales opcionales asociados a una orden (seleccionados del inventario)
        modelBuilder.Entity<ProductionOrderMaterialRequirement>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.QuantityRequired).HasPrecision(18, 2);
            e.Property(r => r.QuantityDelivered).HasPrecision(18, 2);
            e.Property(r => r.QuantityReentered).HasPrecision(18, 2).HasDefaultValue(0m);
            e.Property(r => r.CostoUnitarioEntrega).HasPrecision(18, 4);
            e.Property(r => r.Observations).HasMaxLength(500);
            e.HasOne(r => r.ProductionOrder)
                .WithMany(o => o.MaterialRequirements)
                .HasForeignKey(r => r.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(r => r.Material)
                .WithMany()
                .HasForeignKey(r => r.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => r.ProductionOrderId);
            e.HasIndex(r => new { r.ProductionOrderId, r.MaterialId }).IsUnique();
            e.Ignore(r => r.QuantityPending);
            e.Ignore(r => r.IsFullyDelivered);
        });

        // Snapshot de BOM al crear la orden
        modelBuilder.Entity<ProductionOrderBomSnapshot>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.MaterialCode).HasMaxLength(40).IsRequired();
            e.Property(s => s.MaterialName).HasMaxLength(120).IsRequired();
            e.Property(s => s.QuantityPerUnit).HasPrecision(18, 2);
            e.HasOne(s => s.ProductionOrder)
                .WithMany(o => o.BomSnapshots)
                .HasForeignKey(s => s.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.Material)
                .WithMany()
                .HasForeignKey(s => s.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(s => s.ProductionOrderId);
        });

        // --- MaterialRequest ---
        modelBuilder.Entity<MaterialRequest>(e =>
        {
            e.HasKey(r => r.Id); // PK de la solicitud
            e.Property(r => r.Quantity).HasPrecision(18, 2); // Cantidad pedida (puede ser decimal)
            // A qué material y a qué orden pertenece la solicitud
            e.HasOne(r => r.Material).WithMany(m => m.Requests).HasForeignKey(r => r.MaterialId);
            e.HasOne(r => r.ProductionOrder).WithMany(o => o.MaterialRequests).HasForeignKey(r => r.ProductionOrderId);
            // Solicitante (nullable: filas legacy); Restrict para no borrar historial al borrar usuario
            e.HasOne(r => r.Solicitante)
                .WithMany()
                .HasForeignKey(r => r.SolicitanteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => r.SolicitanteId);
        });

        // --- Ficha ---
        modelBuilder.Entity<Ficha>(e =>
        {
            e.HasKey(f => f.Id); // PK de la ficha
            e.Property(f => f.NumeroGrupo).HasMaxLength(30).IsRequired(); // FICHA-T1, FICHA-C2...
            e.Property(f => f.Turno).HasMaxLength(20).IsRequired(); // Mañana, Tarde...
            e.Property(f => f.AssignedOrderText).HasMaxLength(100); // Orden escrita a mano
            // Cada ficha está ligada a una orden de producción
            e.HasOne(f => f.ProductionOrder).WithMany(o => o.Fichas).HasForeignKey(f => f.ProductionOrderId);
            // Si borran el usuario instructor, dejo la ficha pero sin vínculo
            e.HasOne(f => f.InstructorUser)
                .WithMany()
                .HasForeignKey(f => f.InstructorUserId)
                .OnDelete(DeleteBehavior.SetNull); // No borro la ficha, solo pongo null
        });

        // --- FichaInstructor (M2M) ---
        modelBuilder.Entity<FichaInstructor>(e =>
        {
            e.HasKey(x => new { x.FichaId, x.UserId }); // Un instructor una sola vez por ficha
            e.Property(x => x.Proceso).HasMaxLength(60); // Proceso del instructor en esa ficha
            e.HasOne(x => x.Ficha)
                .WithMany(f => f.Instructors)
                .HasForeignKey(x => x.FichaId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId);
        });

        // --- QualityRecord ---
        modelBuilder.Entity<QualityRecord>(e =>
        {
            e.HasKey(q => q.Id); // PK del registro de calidad
            e.Property(q => q.MotivoReproceso).HasMaxLength(300); // Por qué va a reproceso
            e.Property(q => q.Responsable).HasMaxLength(120); // Quién responde por el reproceso
            // Inspección ligada a una orden
            e.HasOne(q => q.ProductionOrder).WithMany(o => o.QualityRecords).HasForeignKey(q => q.ProductionOrderId);
            e.Property(q => q.Clasificacion).HasConversion<string>().HasMaxLength(20);
        });

        // --- ProductionSession ---
        modelBuilder.Entity<ProductionSession>(e =>
        {
            e.HasKey(s => s.Id); // PK de la sesión diaria
            e.Property(s => s.Observations).HasMaxLength(500); // Notas del instructor ese día
            e.HasOne(s => s.Ficha).WithMany().HasForeignKey(s => s.FichaId); // En qué ficha trabajó
            e.HasOne(s => s.ProductionOrder).WithMany().HasForeignKey(s => s.ProductionOrderId); // Orden asociada
            // Quién registró la sesión — si borran al usuario, queda null
            e.HasOne(s => s.RegisteredByUser)
                .WithMany()
                .HasForeignKey(s => s.RegisteredByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        // Requisitos funcionales del proyecto (RF01, RF02...)
        modelBuilder.Entity<FunctionalRequirement>(e =>
        {
            e.HasKey(r => r.Id); // PK del RF
            e.Property(r => r.Code).HasMaxLength(10).IsRequired(); // RF01, RF02...
            e.HasIndex(r => r.Code).IsUnique(); // No repetir códigos
        });

        // Requisitos no funcionales (RNF01, RNF02...)
        modelBuilder.Entity<NonFunctionalRequirement>(e =>
        {
            e.HasKey(r => r.Id); // PK del RNF
            e.Property(r => r.Code).HasMaxLength(10).IsRequired(); // RNF01, RNF02...
            e.HasIndex(r => r.Code).IsUnique(); // Tampoco repetir acá
        });

        // --- User ---
        modelBuilder.Entity<User>(e =>
        {
            e.HasKey(u => u.Id); // PK del usuario
            e.Property(u => u.Nombre).HasMaxLength(120).IsRequired(); // Nombre completo
            e.Property(u => u.Email).HasMaxLength(160).IsRequired(); // Correo de login
            e.Property(u => u.PasswordHash).HasMaxLength(256).IsRequired(); // Hash, nunca la clave en claro
            e.Property(u => u.Rol).HasMaxLength(40).IsRequired(); // Administrador, Instructor, EncargadoDeBodega...
            e.Property(u => u.PermisosExtendidos).HasMaxLength(500); // Permisos extra si aplica
            e.Property(u => u.PhotoPath).HasMaxLength(260); // /Account/Photo/{id} o una ruta legado en disco
            e.Property(u => u.FuncionDescripcion).HasMaxLength(800); // Descripción del cargo
            // true por defecto: las cuentas que ya existen siguen pudiendo entrar.
            // El sentinel es true para que un alta con EmailConfirmed = false sí se persista
            // (si el sentinel fuera false, EF omitiría el valor y la BD aplicaría el default true).
            e.Property(u => u.EmailConfirmed).HasDefaultValue(true).HasSentinel(true);
            e.HasIndex(u => u.Email).IsUnique(); // Un email = una cuenta
            // Un instructor puede tener una ficha asignada como "principal"
            e.HasOne(u => u.FichaAsignada)
                .WithMany()
                .HasForeignKey(u => u.FichaAsignadaId)
                .OnDelete(DeleteBehavior.SetNull); // Si borran la ficha, el usuario sigue
        });

        // Aceptación de la política. No se rellena para cuentas viejas: la fila nace cuando la persona acepta.
        modelBuilder.Entity<AceptacionTratamiento>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.VersionPolitica).HasMaxLength(20).IsRequired();
            e.Property(a => a.DireccionIp).HasMaxLength(64);
            e.HasIndex(a => new { a.UserId, a.VersionPolitica });
            e.HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserProfilePhoto>(e =>
        {
            e.HasKey(p => p.UserId);
            e.Property(p => p.Content).IsRequired();
            e.Property(p => p.ContentType).HasMaxLength(100).IsRequired();
            e.Property(p => p.FileName).HasMaxLength(260).IsRequired();
            e.HasOne(p => p.User)
                .WithOne()
                .HasForeignKey<UserProfilePhoto>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EmailOutboxMessage>(e =>
        {
            e.ToTable("EmailOutboxMessages");
            e.HasKey(m => m.Id);
            e.Property(m => m.ToEmail).HasMaxLength(160).IsRequired();
            e.Property(m => m.ToName).HasMaxLength(120).IsRequired();
            e.Property(m => m.Subject).HasMaxLength(300).IsRequired();
            e.Property(m => m.Body).IsRequired();
            e.Property(m => m.AttachmentNames).HasMaxLength(500);
        });

        modelBuilder.Entity<DataProtectionKey>(e =>
        {
            e.ToTable("DataProtectionKeys");
            e.Property(k => k.FriendlyName).HasMaxLength(256);
            e.Property(k => k.Xml).IsRequired();
        });

        // --- UserPlantaInventario (M2M encargadoDeBodega ↔ plantaInventario; reemplaza Users.PlantaInventarioId singular) ---
        modelBuilder.Entity<UserPlantaInventario>(e =>
        {
            e.HasKey(x => new { x.UserId, x.PlantaInventarioId });
            e.HasOne(x => x.User)
                .WithMany(u => u.UserPlantasInventario)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PlantaInventario)
                .WithMany(b => b.Encargados)
                .HasForeignKey(x => x.PlantaInventarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.PlantaInventarioId);
        });

        // Preferencias de alertas por usuario (qué tipo de notificación quiere recibir)
        modelBuilder.Entity<AlertPreference>(e =>
        {
            e.HasKey(a => a.Id); // PK de la preferencia
            // Un usuario no puede tener dos prefs del mismo tipo
            e.HasIndex(a => new { a.UserId, a.AlertType }).IsUnique();
            // Si borran al usuario, se van sus preferencias también
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Historial de alertas que ya se mandaron
        modelBuilder.Entity<AlertDelivery>(e =>
        {
            e.HasKey(a => a.Id); // PK del envío
            e.Property(a => a.Subject).HasMaxLength(200).IsRequired(); // Asunto del correo
            e.Property(a => a.Body).HasMaxLength(4000).IsRequired(); // Cuerpo del mensaje
            e.Property(a => a.Channel).HasMaxLength(40).IsRequired(); // Email, etc.
            // Borrar usuario = borrar su historial de alertas
            e.HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });


        // --- SolicitudMaterial (PorGrupo SENA o InsumosLibres; paralelo a MaterialRequest) ---
        modelBuilder.Entity<SolicitudMaterial>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Codigo).HasMaxLength(20).IsRequired();
            e.HasIndex(s => s.Codigo).IsUnique();
            e.Property(s => s.Observaciones).HasMaxLength(500);
            e.Property(s => s.Estado).HasConversion<string>().HasMaxLength(30);
            e.Property(s => s.Tipo).HasConversion<string>().HasMaxLength(30)
                .HasDefaultValue(SolicitudMaterialTipo.PorFicha);
            e.Property(s => s.DescripcionLibre).HasMaxLength(2000);
            e.HasOne(s => s.Ficha)
                .WithMany()
                .HasForeignKey(s => s.FichaId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.ProductionOrder)
                .WithMany()
                .HasForeignKey(s => s.ProductionOrderId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(s => s.Solicitante)
                .WithMany()
                .HasForeignKey(s => s.SolicitanteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.ResueltoPor)
                .WithMany()
                .HasForeignKey(s => s.ResueltoPorId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(s => s.FichaId);
            e.HasIndex(s => s.ProductionOrderId);
            e.HasIndex(s => s.SolicitanteId);
            e.HasIndex(s => s.Estado);
            e.HasIndex(s => s.Tipo);
            e.HasOne(s => s.PlantaInventario)
                .WithMany(b => b.Solicitudes)
                .HasForeignKey(s => s.PlantaInventarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(s => s.PlantaInventarioId);
            e.HasQueryFilter(s => !RestrictToAssignedPlantasInventario || CurrentPlantaInventarioIds.Contains(s.PlantaInventarioId));
        });

        // --- DetalleSolicitudMaterial ---
        modelBuilder.Entity<DetalleSolicitudMaterial>(e =>
        {
            e.HasKey(d => d.Id);
            e.Property(d => d.CantidadSolicitada).HasPrecision(18, 2);
            e.Property(d => d.CantidadAprobada).HasPrecision(18, 2);
            e.Property(d => d.EstadoItem).HasConversion<string>().HasMaxLength(30);
            e.Property(d => d.DescripcionItem).HasMaxLength(500);
            e.HasOne(d => d.SolicitudMaterial)
                .WithMany(s => s.Detalles)
                .HasForeignKey(d => d.SolicitudMaterialId)
                .OnDelete(DeleteBehavior.Cascade);
            // Sin colección inversa en Material (no se modifica esa entidad)
            e.HasOne(d => d.Material)
                .WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(d => d.MaterialId);
        });

        // --- EntregaMaterial (1:1 con SolicitudMaterial) ---
        modelBuilder.Entity<EntregaMaterial>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Codigo).HasMaxLength(20).IsRequired();
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Observaciones).HasMaxLength(500);
            e.HasOne(x => x.SolicitudMaterial)
                .WithOne(s => s.Entrega)
                .HasForeignKey<EntregaMaterial>(x => x.SolicitudMaterialId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.SolicitudMaterialId).IsUnique();
            e.HasOne(x => x.EncargadoDeBodega)
                .WithMany()
                .HasForeignKey(x => x.EncargadoDeBodegaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Códigos hasheados de reset y de confirmación de correo (nunca el código en claro)
        modelBuilder.Entity<PasswordResetToken>(e =>
        {
            e.HasKey(t => t.Id); // PK del código
            e.Property(t => t.TokenHash).HasMaxLength(128).IsRequired(); // Hash SHA del código
            e.Property(t => t.Purpose).HasMaxLength(32).IsRequired()
                .HasDefaultValue(VerificationCodePurpose.PasswordReset);
            e.Property(t => t.FailedAttempts).HasDefaultValue(0);
            e.HasIndex(t => t.TokenHash); // Para buscar rápido al validar
            e.HasIndex(t => new { t.UserId, t.Purpose, t.CreatedAtUtc }); // Rate limit por usuario y flujo
            // Si borran al usuario, sus códigos también se van
            e.HasOne(t => t.User)
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // --- Flujo MES: plantillas por producto ---
        modelBuilder.Entity<ProductFlowTemplate>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.ProductName).HasMaxLength(80).IsRequired();
            e.Property(t => t.Name).HasMaxLength(120).IsRequired();
            e.HasIndex(t => t.ProductName);
        });

        modelBuilder.Entity<ProductFlowStageTemplate>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Name).HasMaxLength(80).IsRequired();
            e.HasOne(s => s.Template)
                .WithMany(t => t.Stages)
                .HasForeignKey(s => s.ProductFlowTemplateId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(s => new { s.ProductFlowTemplateId, s.SortOrder });
        });

        modelBuilder.Entity<ProductionOrderStage>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.Name).HasMaxLength(80).IsRequired();
            e.Property(s => s.Status).HasConversion<string>().HasMaxLength(30);
            e.Property(s => s.Observations).HasMaxLength(1000);
            e.HasOne(s => s.ProductionOrder)
                .WithMany(o => o.Stages)
                .HasForeignKey(s => s.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(s => s.InstructorUser)
                .WithMany()
                .HasForeignKey(s => s.InstructorUserId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(s => new { s.ProductionOrderId, s.SortOrder });
            e.Ignore(s => s.QuantityAvailable);
        });

        modelBuilder.Entity<ProductionOrderStageMovement>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.MovementType).HasMaxLength(30).IsRequired();
            e.Property(m => m.Motive).HasMaxLength(200);
            e.Property(m => m.Observations).HasMaxLength(1000);
            e.HasOne(m => m.ProductionOrder)
                .WithMany(o => o.StageMovements)
                .HasForeignKey(m => m.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.FromStage)
                .WithMany()
                .HasForeignKey(m => m.FromStageId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.ToStage)
                .WithMany()
                .HasForeignKey(m => m.ToStageId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.ActorUser)
                .WithMany()
                .HasForeignKey(m => m.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.AuthorizedByUser)
                .WithMany()
                .HasForeignKey(m => m.AuthorizedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(m => m.ProductionOrderId);
        });

        modelBuilder.Entity<ProductionOrderHistoryEntry>(e =>
        {
            e.HasKey(h => h.Id);
            e.Property(h => h.EventType).HasConversion<string>().HasMaxLength(40);
            e.Property(h => h.Message).HasMaxLength(500).IsRequired();
            e.Property(h => h.ActorUserName).HasMaxLength(120);
            e.Property(h => h.StageName).HasMaxLength(80);
            e.HasOne(h => h.ProductionOrder)
                .WithMany(o => o.HistoryEntries)
                .HasForeignKey(h => h.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(h => new { h.ProductionOrderId, h.AtUtc });
        });

        modelBuilder.Entity<FinishedGoodStock>(e =>
        {
            e.HasKey(f => f.Id);
            e.Property(f => f.ProductName).HasMaxLength(80).IsRequired();
            e.Property(f => f.Stock).HasPrecision(18, 2);
            e.HasIndex(f => f.ProductName).IsUnique();
        });

        modelBuilder.Entity<FinishedGoodMovement>(e =>
        {
            e.HasKey(f => f.Id);
            e.Property(f => f.ProductName).HasMaxLength(80).IsRequired();
            e.Property(f => f.Quantity).HasPrecision(18, 2);
            e.Property(f => f.Observations).HasMaxLength(1000);
            e.HasOne(f => f.ProductionOrder)
                .WithMany()
                .HasForeignKey(f => f.ProductionOrderId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(f => f.ActorUser)
                .WithMany()
                .HasForeignKey(f => f.ActorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(f => f.ProductName);
        });

        modelBuilder.Entity<InstructorStagePermission>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.StageName).HasMaxLength(80).IsRequired();
            e.HasOne(p => p.User)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(p => new { p.UserId, p.StageName }).IsUnique();
        });

        // Ledger de movimientos de inventario (append-only)
        modelBuilder.Entity<StockMovement>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Cantidad).HasPrecision(18, 2);
            e.Property(m => m.StockResultante).HasPrecision(18, 2);
            e.Property(m => m.CostoUnitario).HasPrecision(18, 4);
            e.Property(m => m.TipoMovimiento).HasConversion<string>().HasMaxLength(40);
            e.Property(m => m.Origen).HasConversion<string>().HasMaxLength(40);
            e.Property(m => m.Referencia).HasMaxLength(120);
            e.HasOne(m => m.Material)
                .WithMany(mat => mat.StockMovements)
                .HasForeignKey(m => m.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Usuario)
                .WithMany()
                .HasForeignKey(m => m.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(s => !RestrictToAssignedPlantasInventario || CurrentPlantaInventarioIds.Contains(s.Material.PlantaInventarioId));
            e.HasIndex(m => m.FechaUtc);
            e.HasIndex(m => m.MaterialId);
            e.HasIndex(m => m.UsuarioId);
        });

        // Auditoría de ediciones de campos de orden (gap #2)
        modelBuilder.Entity<OrderChangeLog>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Campo).HasMaxLength(80).IsRequired();
            e.Property(c => c.ValorAnterior).HasMaxLength(500);
            e.Property(c => c.ValorNuevo).HasMaxLength(500);
            e.HasOne(c => c.ProductionOrder)
                .WithMany(o => o.ChangeLogs)
                .HasForeignKey(c => c.ProductionOrderId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Usuario)
                .WithMany()
                .HasForeignKey(c => c.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.ProductionOrderId);
            e.HasIndex(c => c.FechaUtc);
        });

        // Auditoría global transversal (ActivityLog); sin FK a Users para preservar historial
        modelBuilder.Entity<ActivityLog>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.UserName).HasMaxLength(120).IsRequired();
            e.Property(a => a.Action).HasMaxLength(80).IsRequired();
            e.Property(a => a.Entity).HasMaxLength(80).IsRequired();
            e.Property(a => a.EntityId).HasMaxLength(80);
            e.Property(a => a.Details).HasMaxLength(2000);
            e.HasIndex(a => a.Timestamp);
            e.HasIndex(a => a.UserId);
            e.HasIndex(a => a.Action);
        });

        modelBuilder.Entity<ConsumoMaterial>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Cantidad).HasPrecision(18, 2);
            e.Property(c => c.CostoUnitarioAlMomento).HasPrecision(18, 4);
            e.HasOne(c => c.ProductionOrder)
                .WithMany(o => o.Consumos)
                .HasForeignKey(c => c.ProductionOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Material)
                .WithMany(m => m.Consumos)
                .HasForeignKey(c => c.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.Responsable)
                .WithMany()
                .HasForeignKey(c => c.ResponsableUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.GrupoConfeccion)
                .WithMany(g => g.Consumos)
                .HasForeignKey(c => c.GrupoConfeccionId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(c => c.OrderMaterialRequirement)
                .WithMany()
                .HasForeignKey(c => c.OrderMaterialRequirementId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_ConsumosMaterial_ReqMaterialOrden");
            e.HasOne(c => c.SolicitudMaterial)
                .WithMany()
                .HasForeignKey(c => c.SolicitudMaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.SolicitudMaterialId);
            e.HasIndex(c => c.ProductionOrderId);
            e.HasIndex(c => c.OrderMaterialRequirementId);
            e.HasIndex(c => c.MaterialId);
            e.HasIndex(c => c.FechaUtc);
            e.HasIndex(c => c.GrupoConfeccionId);
        });

        modelBuilder.Entity<GrupoConfeccion>(e =>
        {
            e.HasKey(g => g.Id);
            e.HasOne(g => g.ProductionOrder)
                .WithMany(o => o.GruposConfeccion)
                .HasForeignKey(g => g.ProductionOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(g => g.Instructor)
                .WithMany()
                .HasForeignKey(g => g.InstructorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(g => g.ProductionOrderId);
            e.HasIndex(g => g.InstructorUserId);
            e.HasIndex(g => g.FechaRealizacion);
        });

        modelBuilder.Entity<ActaMovimiento>(e =>
        {
            e.ToTable("ActasMovimiento");
            e.HasKey(a => a.Id);
            e.Property(a => a.Numero).HasMaxLength(20).IsRequired();
            e.HasIndex(a => a.Numero).IsUnique();
            e.Property(a => a.Tipo).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.Origen).HasConversion<string>().HasMaxLength(30);
            e.Property(a => a.EstadoProductoOrigen).HasConversion<string>().HasMaxLength(40);
            e.Property(a => a.EstadoProductoDestino).HasConversion<string>().HasMaxLength(40);
            e.Property(a => a.Estado)
                .HasDefaultValue(ActaEstado.Firmada)
                .HasSentinel((ActaEstado)(-1));
            e.Property(a => a.MotivoAnulacion).HasMaxLength(500);
            e.Property(a => a.Observaciones).HasMaxLength(1000);
            e.Property(a => a.EntregaNombre).HasMaxLength(120).IsRequired();
            e.Property(a => a.EntregaCargo).HasMaxLength(80);
            e.Property(a => a.EntregaFirmaPng);
            e.Property(a => a.RecibeNombre).HasMaxLength(120).IsRequired();
            e.Property(a => a.RecibeCargo).HasMaxLength(80);
            e.Property(a => a.RecibeFirmaPng);
            e.HasOne(a => a.ProductionOrder)
                .WithMany()
                .HasForeignKey(a => a.ProductionOrderId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(a => a.CreadoPor)
                .WithMany()
                .HasForeignKey(a => a.CreadoPorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.AnuladaPor)
                .WithMany()
                .HasForeignKey(a => a.AnuladaPorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.PlantaOrigen)
                .WithMany()
                .HasForeignKey(a => a.PlantaOrigenId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(a => a.PlantaDestino)
                .WithMany()
                .HasForeignKey(a => a.PlantaDestinoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasMany(a => a.Detalles)
                .WithOne(d => d.ActaMovimiento)
                .HasForeignKey(d => d.ActaMovimientoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(a => a.FechaUtc);
        });

        modelBuilder.Entity<ActaMovimientoDetalle>(e =>
        {
            e.ToTable("ActasMovimientoDetalle");
            e.HasKey(d => d.Id);
            e.Property(d => d.ItemTipo).HasConversion<string>().HasMaxLength(40);
            e.Property(d => d.Descripcion).HasMaxLength(240).IsRequired();
            e.Property(d => d.Cantidad).HasPrecision(18, 4);
            e.Property(d => d.Unidad).HasMaxLength(40);
            e.HasOne(d => d.Material)
                .WithMany()
                .HasForeignKey(d => d.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(d => d.ConsumoMaterial)
                .WithMany()
                .HasForeignKey(d => d.ConsumoMaterialId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(d => d.StockMovement)
                .WithMany()
                .HasForeignKey(d => d.StockMovementId)
                .OnDelete(DeleteBehavior.SetNull);
            e.HasOne(d => d.ProductionOrder)
                .WithMany()
                .HasForeignKey(d => d.ProductionOrderId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.ToTable("AppSettings");
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).HasMaxLength(80);
            e.Property(s => s.Value).HasMaxLength(200).IsRequired();
        });

        modelBuilder.Entity<PrendaTrazable>(e =>
        {
            e.ToTable("PrendasTrazables");
            e.HasKey(p => p.Id);
            e.Property(p => p.Codigo).HasMaxLength(40).IsRequired();
            e.HasIndex(p => p.Codigo).IsUnique();
            e.Property(p => p.ProductName).HasMaxLength(80).IsRequired();
            e.Property(p => p.Talla).HasMaxLength(40);
            e.Property(p => p.Estado).HasConversion<string>().HasMaxLength(40);
            e.Property(p => p.Observaciones).HasMaxLength(500);
            e.HasOne(p => p.ProductionOrder)
                .WithMany(o => o.PrendasTrazables)
                .HasForeignKey(p => p.ProductionOrderId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.CreadoPor)
                .WithMany()
                .HasForeignKey(p => p.CreadoPorUserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p => p.ProductionOrderId);
            e.HasIndex(p => p.CreadoUtc);
        });
    }
}
