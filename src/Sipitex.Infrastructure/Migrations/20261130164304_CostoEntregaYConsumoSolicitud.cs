using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sipitex.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CostoEntregaYConsumoSolicitud : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CostoUnitarioEntrega",
                table: "ProductionOrderMaterialRequirements",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SolicitudMaterialId",
                table: "ConsumosMaterial",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsumosMaterial_SolicitudMaterialId",
                table: "ConsumosMaterial",
                column: "SolicitudMaterialId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConsumosMaterial_SolicitudesMaterial_SolicitudMaterialId",
                table: "ConsumosMaterial",
                column: "SolicitudMaterialId",
                principalTable: "SolicitudesMaterial",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConsumosMaterial_SolicitudesMaterial_SolicitudMaterialId",
                table: "ConsumosMaterial");

            migrationBuilder.DropIndex(
                name: "IX_ConsumosMaterial_SolicitudMaterialId",
                table: "ConsumosMaterial");

            migrationBuilder.DropColumn(
                name: "CostoUnitarioEntrega",
                table: "ProductionOrderMaterialRequirements");

            migrationBuilder.DropColumn(
                name: "SolicitudMaterialId",
                table: "ConsumosMaterial");
        }
    }
}
