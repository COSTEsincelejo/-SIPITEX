using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sipitex.Application.DTOs;
using Sipitex.Application.Interfaces;
using Sipitex.Application.Interfaces.Repositories;
using Sipitex.Application.Interfaces.Services;
using Sipitex.Application.Services;
using Sipitex.Domain.Entities;
using Sipitex.Domain.Enums;
using Sipitex.Web.Controllers;
using Sipitex.Web.Models;

namespace Sipitex.Tests;

/// <summary>
/// Gap #10 (AUDITORIA_ROLES_FUNCIONES): Instructor solo ve/registra calidad de órdenes asignadas.
/// </summary>
public class QualityInstructorScopeTests
{
    private readonly Mock<IQualityRepository> _quality = new();
    private readonly Mock<IProductionOrderRepository> _orders = new();
    private readonly Mock<IProductionOrderService> _orderService = new();
    private readonly Mock<IProductionFlowService> _flow = new();
    private readonly Mock<IUnitOfWork> _uow = new();

    public QualityInstructorScopeTests()
    {
        // Por defecto el MES acepta el movimiento; las pruebas de C8 lo sobrescriben.
        _flow.Setup(f => f.ApplyQualityResultAsync(
                It.IsAny<int>(), It.IsAny<int>(), It.IsAny<QualityResult>(), It.IsAny<string?>(),
                It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Ok("Movidas."));
    }

    private QualityService CreateSut() => new(
        _quality.Object,
        _orders.Object,
        _orderService.Object,
        _flow.Object,
        _uow.Object);

    private static QualityRecord Record(int orderId, string orderNumber, int units = 5) => new()
    {
        Id = orderId * 10,
        ProductionOrderId = orderId,
        ProductionOrder = new ProductionOrder
        {
            Id = orderId,
            OrderNumber = orderNumber,
            ProductName = "Camisa",
            Status = OrderStatus.EnProceso
        },
        UnitsInspected = units,
        Result = QualityResult.Aprobada,
        InspectionDate = DateOnly.FromDateTime(DateTime.Today)
    };

    [Fact]
    public async Task GetRecordsAsync_Instructor_OnlySeesAssignedOrders()
    {
        _quality.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Record(1, "OP-101"), Record(2, "OP-102")]);
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orderService.Setup(s => s.CanAccessOrderAsync(2, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateSut().GetRecordsAsync(10, UserRoles.Instructor, "Laura");

        Assert.Single(result);
        Assert.Equal("OP-101", result[0].OrderNumber);
    }

    [Fact]
    public async Task GetRecordsAsync_Administrador_SeesAll()
    {
        _quality.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([Record(1, "OP-101"), Record(2, "OP-102")]);
        _orderService.Setup(s => s.CanAccessOrderAsync(
                It.IsAny<int>(), 1, UserRoles.Administrador, "Admin", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await CreateSut().GetRecordsAsync(1, UserRoles.Administrador, "Admin");

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task AddRecordAsync_Instructor_OnAssignedOrder_Succeeds()
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 8, QualityResult.Aprobada),
            10, UserRoles.Instructor, "Laura");

        Assert.True(result.Success);
        _quality.Verify(r => r.AddAsync(It.IsAny<QualityRecord>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddRecordAsync_FutureDate_FailsWithoutSaving()
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 8, QualityResult.Aprobada, Date: DateOnly.FromDateTime(DateTime.Today.AddDays(1))),
            10, UserRoles.Instructor, "Laura");

        Assert.False(result.Success);
        Assert.Equal("La fecha de inspección no puede ser futura.", result.Message);
        _quality.Verify(r => r.AddAsync(It.IsAny<QualityRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AddRecordAsync_PastDate_SavesExactDate()
    {
        var inspectionDate = DateOnly.FromDateTime(DateTime.Today.AddDays(-3));
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 8, QualityResult.Aprobada, Date: inspectionDate),
            10, UserRoles.Instructor, "Laura");

        Assert.True(result.Success);
        _quality.Verify(r => r.AddAsync(
            It.Is<QualityRecord>(record => record.InspectionDate == inspectionDate),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddRecordAsync_DefaultDate_SavesToday()
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 8, QualityResult.Aprobada),
            10, UserRoles.Instructor, "Laura");

        Assert.True(result.Success);
        _quality.Verify(r => r.AddAsync(
            It.Is<QualityRecord>(record => record.InspectionDate == DateOnly.FromDateTime(DateTime.Today)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddRecordAsync_Instructor_OnForeignOrder_Fails()
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(2, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(2, 8, QualityResult.Aprobada),
            10, UserRoles.Instructor, "Laura");

        Assert.False(result.Success);
        Assert.Contains("acceso", result.Message, StringComparison.OrdinalIgnoreCase);
        _quality.Verify(r => r.AddAsync(It.IsAny<QualityRecord>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(QualityResult.Aprobada, CalidadClasificacion.Bueno)]
    [InlineData(QualityResult.Reproceso, CalidadClasificacion.Regular)]
    [InlineData(QualityResult.Rechazada, CalidadClasificacion.Malo)]
    public async Task AddRecordAsync_UnSoloDictamen_MueveLasUnidadesYDerivaLaClasificacion(
        QualityResult dictamen, CalidadClasificacion esperada)
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });
        _uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 3, dictamen, MotivoReproceso: "Costura", Responsable: "Laura",
                Clasificacion: CalidadClasificacion.Bueno),
            10, UserRoles.Instructor, "Laura");

        Assert.True(result.Success, result.Message);
        _flow.Verify(f => f.ApplyQualityResultAsync(
            1, 3, dictamen, "Costura", 10, "Laura", UserRoles.Instructor, It.IsAny<CancellationToken>()), Times.Once);
        _quality.Verify(r => r.AddAsync(
            It.Is<QualityRecord>(q => q.UnitsInspected == 3 && q.Result == dictamen && q.Clasificacion == esperada),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AddRecordAsync_SiElMesRechazaElMovimiento_NoRegistraLaInspeccion()
    {
        _orderService.Setup(s => s.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _orders.Setup(r => r.GetByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProductionOrder { Id = 1, OrderNumber = "OP-101", Status = OrderStatus.EnProceso });
        _flow.Setup(f => f.ApplyQualityResultAsync(
                1, 8, QualityResult.Aprobada, It.IsAny<string?>(), 10, "Laura", UserRoles.Instructor, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ServiceResult.Fail("En «Control de Calidad» hay 2 unidades por inspeccionar."));

        var result = await CreateSut().AddRecordAsync(
            new CreateQualityRecordDto(1, 8, QualityResult.Aprobada),
            10, UserRoles.Instructor, "Laura");

        Assert.False(result.Success);
        Assert.Contains("por inspeccionar", result.Message);
        _quality.Verify(r => r.AddAsync(It.IsAny<QualityRecord>(), It.IsAny<CancellationToken>()), Times.Never);
        _uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CanAccessOrderAsync_Instructor_OnlyAssignedViaStage()
    {
        var orders = new Mock<IProductionOrderRepository>();
        var boms = new Mock<IBomRepository>();
        var snapshots = new Mock<IProductionOrderBomSnapshotRepository>();
        var requirements = new Mock<IOrderMaterialRequirementRepository>();
        var flowRepo = new Mock<IProductionFlowRepository>();
        var flowService = new Mock<IProductionFlowService>();
        var changeLogs = new Mock<IOrderChangeLogRepository>();
        var fichas = new Mock<IFichaRepository>();
        var uow = new Mock<IUnitOfWork>();
        var materials = new Mock<IMaterialRepository>();

        orders.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new ProductionOrder { Id = 1, OrderNumber = "OP-101", ProductName = "A", Status = OrderStatus.EnProceso },
            new ProductionOrder { Id = 2, OrderNumber = "OP-102", ProductName = "B", Status = OrderStatus.EnProceso }
        ]);
        flowRepo.Setup(r => r.GetStagesByOrderAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ProductionOrderStage { ProductionOrderId = 1, InstructorUserId = 10 }]);
        flowRepo.Setup(r => r.GetStagesByOrderAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ProductionOrderStage { ProductionOrderId = 2, InstructorUserId = 99 }]);
        fichas.Setup(r => r.GetAllAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var sut = new ProductionOrderService(
            orders.Object, boms.Object, snapshots.Object, requirements.Object,
            flowRepo.Object, flowService.Object, changeLogs.Object, fichas.Object, uow.Object,
            new ProductionConsumptionService(boms.Object, materials.Object, new Mock<IStockMovementRepository>().Object),
            NullLogger<ProductionOrderService>.Instance);

        Assert.True(await sut.CanAccessOrderAsync(1, 10, UserRoles.Instructor, "Laura"));
        Assert.False(await sut.CanAccessOrderAsync(2, 10, UserRoles.Instructor, "Laura"));
        Assert.True(await sut.CanAccessOrderAsync(2, 1, UserRoles.Administrador, "Admin"));
    }

    [Fact]
    public async Task CalidadController_Create_ReturnsForbidWhenOrderNotAccessible()
    {
        var quality = new Mock<IQualityService>();
        var orders = new Mock<IProductionOrderService>();
        orders.Setup(s => s.CanAccessOrderAsync(99, 10, UserRoles.Instructor, "Laura", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var controller = new CalidadController(quality.Object, orders.Object);
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "10"),
            new Claim(ClaimTypes.Role, UserRoles.Instructor),
            new Claim(ClaimTypes.Name, "Laura")
        ], "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };

        var result = await controller.Create(
            new CreateQualityForm { ProductionOrderId = 99, Units = 1, Result = QualityResult.Aprobada },
            CancellationToken.None);

        Assert.IsType<ForbidResult>(result);
        quality.Verify(
            s => s.AddRecordAsync(
                It.IsAny<CreateQualityRecordDto>(),
                It.IsAny<int?>(),
                It.IsAny<string?>(),
                It.IsAny<string?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
