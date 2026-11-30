using Sipitex.Application.DTOs;
using Sipitex.Domain.Entities;

namespace Sipitex.Application.Services;

// Catálogo fijo de módulos y funcionalidades implementadas en SIPITEX
public static class FuncionalidadesCatalog
{
    public static IReadOnlyList<FuncionalidadCatalogItem> Default { get; } =
    [
        // --- Inventario ---
        new("Inventario", "Consultar materiales",
            "Lista el stock de materiales textiles con unidad, mínimo y estado.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}, {UserRoles.Instructor}"),
        new("Inventario", "Consultar historial de movimientos",
            "Lista entradas, salidas, ajustes y aprobaciones con fecha, usuario y cantidad.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}"),
        new("Inventario", "Registrar material",
            "Crea un material nuevo en planta de inventario (nombre, unidad, stock, origen de entrada).",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega} (+ permiso extendido)"),
        new("Inventario", "Editar material",
            "Modifica nombre, unidad y stock mínimo de un material existente.",
            UserRoles.Administrador),
        new("Inventario", "Ajustar stock",
            "Incrementa o descuenta cantidad de un material existente; al aumentar exige origen de entrada.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}"),
        new("Inventario", "Actualizar estado de material",
            "Cambia el estado físico (Bueno, Regular, Deteriorado).",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}"),
        new("Inventario", "Eliminar material",
            "Elimina un material del catálogo de inventario.",
            UserRoles.Administrador),
        new("Inventario", "Solicitar materiales",
            "El pedido se arma en Solicitar insumos y la planta lo resuelve en Solicitudes de materiales. No hay una pantalla aparte de inventario para crear la solicitud.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Inventario", "Aprobar / rechazar solicitud",
            "La cola se resuelve en Solicitudes de materiales, dentro de Plantas de inventario.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega} (+ permiso extendido)"),

        // --- Órdenes ---
        new("Órdenes de producción", "Consultar órdenes",
            "Muestra órdenes OP con meta, avance, estado y fecha límite.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}, {UserRoles.Instructor}"),
        new("Órdenes de producción", "Crear orden",
            "Registra una nueva orden de producción con producto y cantidades. Al crear queda Pendiente hasta que el Administrador la apruebe.",
            $"{UserRoles.Administrador} (+ permiso extendido Ordenes.Crear para Instructor)"),
        new("Órdenes de producción", "Aprobar orden",
            "Pasa una orden de Pendiente a EnProceso; habilita producción, MES y entrega física de materiales.",
            UserRoles.Administrador),
        new("Órdenes de producción", "Editar orden",
            "Modifica producto, cantidad, fecha límite y cliente; cada campo cambia genera OrderChangeLog.",
            UserRoles.Administrador),
        new("Órdenes de producción", "Cancelar orden",
            "Pasa la orden a Cancelada sin revertir stock ni generar movimientos de inventario.",
            UserRoles.Administrador),
        new("Órdenes de producción", "Registrar avance",
            "Suma unidades producidas a una orden en proceso (aprobada).",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),

        // --- MRP ---
        new("Recetas de prendas (MRP)", "Consultar BOM",
            "Lista productos BOM (ficha técnica) y sus componentes. Instructor: solo las asignadas.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}, {UserRoles.Instructor}"),
        new("Recetas de prendas (MRP)", "Simular requerimientos",
            "Calcula necesidad de materiales según producto y cantidad a producir.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega} (+ permiso extendido)"),
        new("Recetas de prendas (MRP)", "Crear / editar producto BOM",
            "Mantiene el catálogo de productos y componentes de la ficha técnica.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega} (+ permiso extendido Mrp.GestionarFichas)"),
        new("Recetas de prendas (MRP)", "Asignar instructor a ficha técnica",
            "Asigna o quita instructores autorizados a consultar una ficha técnica (BOM).",
            UserRoles.Administrador),
        new("Recetas de prendas (MRP)", "Eliminar producto BOM",
            "Quita un producto del catálogo BOM.",
            UserRoles.Administrador),

        // --- Fichas ---
        new("Fichas & producción", "Consultar fichas",
            "Lista fichas de formación con instructores, turno y orden asociada.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Fichas & producción", "Crear ficha",
            "Registra una ficha de producción con código, proceso e instructores.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Fichas & producción", "Asignar / quitar instructor",
            "Gestiona instructores de una ficha y su proceso asignado.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Fichas & producción", "Registrar producción",
            "Registra unidades producidas por ficha (completo o registro rápido).",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),

        // --- Solicitudes material (ficha) ---
        new("Solicitudes de material", "Mis solicitudes",
            "Lista y crea solicitudes multi-ítem ligadas a ficha de formación.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Solicitudes de material", "Ver detalle de solicitud",
            "Consulta ítems, estado y resolución de una solicitud.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),

        // --- PlantaInventario ---
        new("PlantaInventario — solicitudes", "Cola de solicitudes",
            "Lista solicitudes de material pendientes o resueltas. Encargado: su planta. Instructor: sus grupos. Admin: todas.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("PlantaInventario — solicitudes", "Resolver solicitud",
            "Aprueba o rechaza una solicitud y genera código de entrega.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}"),
        new("PlantaInventario — órdenes", "Entregar material a órdenes",
            "Consulta y entrega insumos asociados a órdenes. Instructor: solo consulta las suyas.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("PlantaInventario — órdenes", "Devolver sobrantes",
            "Registra materiales o producto terminado que regresan desde Trazo, Corte, Confección, Control de Calidad o Terminado.",
            $"{UserRoles.Administrador}, {UserRoles.EncargadoDeBodega}"),

        // --- Calidad ---
        new("Control de calidad", "Consultar inspecciones",
            "Historial de inspecciones con resultado y motivo de reproceso. Instructor: solo órdenes asignadas.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),
        new("Control de calidad", "Registrar inspección",
            "Registra unidades inspeccionadas y resultado (Aprobado / Reproceso) sobre órdenes propias (Instructor) o todas (Admin).",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}"),

        // --- Estadísticas ---
        new("Estadísticas", "Dashboard KPI",
            "Indicadores de producción, calidad, órdenes activas y stock bajo.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),

        // --- Reportes ---
        new("Reportes", "Exportar inventario",
            "Descarga reporte de inventario en PDF o Excel.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("Reportes", "Exportar órdenes",
            "Descarga reporte de órdenes de producción en PDF o Excel.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("Reportes", "Exportar calidad",
            "Descarga reporte de inspecciones de calidad en PDF o Excel.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("Reportes", "Exportar dashboard",
            "Descarga resumen KPI del dashboard en PDF o Excel.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),

        // --- Alertas ---
        new("Alertas", "Preferencias de alerta",
            "Activa o desactiva notificaciones por correo según tipo de alerta.",
            $"{UserRoles.Administrador}, {UserRoles.Instructor}, {UserRoles.EncargadoDeBodega}"),
        new("Alertas", "Evaluar alertas",
            "Ejecuta la evaluación programada y envía correos pendientes.",
            UserRoles.Administrador),

        // --- Administración ---
        new("Administración", "Gestión de usuarios",
            "Lista, crea, edita, activa/desactiva y elimina (hard delete si no hay dependencias) cuentas del sistema, incluidos Administradores.",
            UserRoles.Administrador),
        new("Administración", "Asignar roles y permisos",
            "Define rol (Administrador/Instructor/EncargadoDeBodega), ficha, plantaInventario (si es EncargadoDeBodega) y permisos extendidos.",
            UserRoles.Administrador),
        new("Administración", "Gestionar plantasInventario",
            "Lista y crea plantasInventario físicas. Un encargadoDeBodega debe quedar asignado a una plantaInventario para ver su cola de solicitudes.",
            UserRoles.Administrador),
        new("Administración", "Consultar auditoría",
            "Bitácora de quién hizo qué en acciones críticas: usuarios (incl. plantasInventario asignadas), plantasInventario, órdenes de producción y ficha técnica BOM.",
            UserRoles.Administrador),
        new("Administración", "Descargar reporte de funcionalidades",
            "Genera un documento Word con el catálogo de módulos del sistema.",
            UserRoles.Administrador),

        // --- Cuenta ---
        new("Cuenta", "Iniciar / cerrar sesión",
            "Autenticación por correo y contraseña con cookie de sesión.",
            "Todos los roles"),
        new("Cuenta", "Recuperar contraseña",
            "Solicita y aplica restablecimiento de contraseña por correo.",
            "Todos los roles"),
        new("Cuenta", "Mi perfil",
            "Actualiza nombre, foto, descripción de función y contraseña.",
            "Todos los roles")
    ];
}
