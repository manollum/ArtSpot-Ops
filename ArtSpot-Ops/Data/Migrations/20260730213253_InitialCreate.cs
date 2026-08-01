using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ArtSpot_Ops.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FuncionSnapshot",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExternalFunctionKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Hora = table.Column<TimeOnly>(type: "time", nullable: false),
                    Sala = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ExternalSalaId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CapacidadImportada = table.Column<int>(type: "int", nullable: true),
                    CapacidadOperativa = table.Column<int>(type: "int", nullable: true),
                    CapacidadModificadaManualmente = table.Column<bool>(type: "bit", nullable: false),
                    MotivoCambioCapacidad = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FuncionSnapshot", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Sincronizacion",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Inicio = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Fin = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Exitosa = table.Column<bool>(type: "bit", nullable: false),
                    EventosRecibidos = table.Column<int>(type: "int", nullable: false),
                    ReservasProcesadas = table.Column<int>(type: "int", nullable: false),
                    ReservasConError = table.Column<int>(type: "int", nullable: false),
                    MensajeResumen = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sincronizacion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReservaSnapshot",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ExternalReservationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    FuncionSnapshotId = table.Column<long>(type: "bigint", nullable: false),
                    Colegio = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AlumnosEsperados = table.Column<int>(type: "int", nullable: false),
                    PrecioTicket = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Confirmado = table.Column<bool>(type: "bit", nullable: false),
                    ObservacionesResumen = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExternalDataHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Activa = table.Column<bool>(type: "bit", nullable: false),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservaSnapshot", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReservaSnapshot_FuncionSnapshot_FuncionSnapshotId",
                        column: x => x.FuncionSnapshotId,
                        principalTable: "FuncionSnapshot",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistroAsistencia",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FuncionSnapshotId = table.Column<long>(type: "bigint", nullable: false),
                    ReservaSnapshotId = table.Column<long>(type: "bigint", nullable: true),
                    NombreColegio = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    EsInesperado = table.Column<bool>(type: "bit", nullable: false),
                    AlumnosPresentes = table.Column<int>(type: "int", nullable: false),
                    AlumnosEsperados = table.Column<int>(type: "int", nullable: false),
                    ValorTicket = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Efectivo = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Transferencia = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AceptaEfectivo = table.Column<bool>(type: "bit", nullable: false),
                    AceptaTransferencia = table.Column<bool>(type: "bit", nullable: false),
                    SobreventaAutorizada = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistroAsistencia", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistroAsistencia_FuncionSnapshot_FuncionSnapshotId",
                        column: x => x.FuncionSnapshotId,
                        principalTable: "FuncionSnapshot",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistroAsistencia_ReservaSnapshot_ReservaSnapshotId",
                        column: x => x.ReservaSnapshotId,
                        principalTable: "ReservaSnapshot",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FuncionSnapshot_ExternalFunctionKey",
                table: "FuncionSnapshot",
                column: "ExternalFunctionKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegistroAsistencia_FuncionSnapshotId_ReservaSnapshotId",
                table: "RegistroAsistencia",
                columns: new[] { "FuncionSnapshotId", "ReservaSnapshotId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistroAsistencia_ReservaSnapshotId",
                table: "RegistroAsistencia",
                column: "ReservaSnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_ReservaSnapshot_ExternalReservationId",
                table: "ReservaSnapshot",
                column: "ExternalReservationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReservaSnapshot_FuncionSnapshotId",
                table: "ReservaSnapshot",
                column: "FuncionSnapshotId");

            migrationBuilder.CreateIndex(
                name: "IX_Sincronizacion_Inicio",
                table: "Sincronizacion",
                column: "Inicio");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistroAsistencia");

            migrationBuilder.DropTable(
                name: "Sincronizacion");

            migrationBuilder.DropTable(
                name: "ReservaSnapshot");

            migrationBuilder.DropTable(
                name: "FuncionSnapshot");
        }
    }
}
