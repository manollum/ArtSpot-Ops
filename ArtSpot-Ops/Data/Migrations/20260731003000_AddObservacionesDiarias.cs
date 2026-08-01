using ArtSpot_Ops.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtSpot_Ops.Data.Migrations;

[DbContext(typeof(ArtSpotOpsDbContext))]
[Migration("20260731003000_AddObservacionesDiarias")]
public partial class AddObservacionesDiarias : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ObservacionDiaria",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                NombreEncargado = table.Column<string>(
                    type: "nvarchar(120)", maxLength: 120, nullable: false),
                Texto = table.Column<string>(
                    type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreadaAt = table.Column<DateTimeOffset>(
                    type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ObservacionDiaria", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ObservacionDiaria_Fecha_CreadaAt",
            table: "ObservacionDiaria",
            columns: new[] { "Fecha", "CreadaAt" });
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "ObservacionDiaria");
    }
}
