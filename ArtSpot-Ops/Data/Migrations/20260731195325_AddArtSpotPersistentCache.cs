using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtSpot_Ops.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddArtSpotPersistentCache : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ArtSpotCache",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    DatosJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ActualizadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArtSpotCache", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArtSpotCache_Fecha",
                table: "ArtSpotCache",
                column: "Fecha",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArtSpotCache");
        }
    }
}
