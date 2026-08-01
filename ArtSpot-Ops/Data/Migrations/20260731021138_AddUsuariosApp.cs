using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtSpot_Ops.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddUsuariosApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UsuarioApp",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Email = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    EmailNormalizado = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Activo = table.Column<bool>(type: "bit", nullable: false),
                    EsAdministrador = table.Column<bool>(type: "bit", nullable: false),
                    CreadoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UltimoAccesoAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsuarioApp", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UsuarioApp_EmailNormalizado",
                table: "UsuarioApp",
                column: "EmailNormalizado",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UsuarioApp");
        }
    }
}
