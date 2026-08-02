using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtSpot_Ops.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddObservationAuthorUserId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AutorUsuarioId",
                table: "ObservacionDiaria",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ObservacionDiaria_AutorUsuarioId",
                table: "ObservacionDiaria",
                column: "AutorUsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ObservacionDiaria_AutorUsuarioId",
                table: "ObservacionDiaria");

            migrationBuilder.DropColumn(
                name: "AutorUsuarioId",
                table: "ObservacionDiaria");
        }
    }
}
