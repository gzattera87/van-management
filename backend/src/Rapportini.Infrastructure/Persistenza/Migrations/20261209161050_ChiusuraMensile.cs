using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class ChiusuraMensile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PeriodiMensili",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Mese = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    ChiusoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    ChiusoDaId = table.Column<int>(type: "integer", nullable: true),
                    AnomalieIgnorate = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodiMensili", x => x.Id);
                    table.UniqueConstraint("AK_PeriodiMensili_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_PeriodiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "FK_PeriodiMensili_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PeriodiMensili_Dipendenti_ChiusoDaId",
                        column: x => x.ChiusoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistriPeriodi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PeriodoMensileId = table.Column<int>(type: "integer", nullable: false),
                    DaStato = table.Column<short>(type: "smallint", nullable: false),
                    AStato = table.Column<short>(type: "smallint", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistriPeriodi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistriPeriodi_Dipendenti_DipendenteId",
                        column: x => x.DipendenteId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistriPeriodi_PeriodiMensili_PeriodoMensileId",
                        column: x => x.PeriodoMensileId,
                        principalTable: "PeriodiMensili",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReportClientiMese",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    PeriodoMensileId = table.Column<int>(type: "integer", nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    ImportoManodopera = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ImportoAttrezzature = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ImportoTrasferta = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Imponibile = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    AliquotaIva = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Totale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    StatoFatturazione = table.Column<short>(type: "smallint", nullable: false),
                    NumeroFattura = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    DataFattura = table.Column<DateOnly>(type: "date", nullable: true),
                    TotaleFatturato = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    NoteFatturazione = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportClientiMese", x => x.Id);
                    table.CheckConstraint("CK_ReportClientiMese_Fatturato", "\"StatoFatturazione\" <> 2 OR (\"NumeroFattura\" IS NOT NULL AND \"DataFattura\" IS NOT NULL)");
                    table.CheckConstraint("CK_ReportClientiMese_Importi", "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0");
                    table.ForeignKey(
                        name: "FK_ReportClientiMese_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportClientiMese_PeriodiMensili_AziendaId_PeriodoMensileId",
                        columns: x => new { x.AziendaId, x.PeriodoMensileId },
                        principalTable: "PeriodiMensili",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PeriodiMensili_AziendaId_Anno_Mese",
                table: "PeriodiMensili",
                columns: new[] { "AziendaId", "Anno", "Mese" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PeriodiMensili_ChiusoDaId",
                table: "PeriodiMensili",
                column: "ChiusoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistriPeriodi_DipendenteId",
                table: "RegistriPeriodi",
                column: "DipendenteId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistriPeriodi_PeriodoMensileId",
                table: "RegistriPeriodi",
                column: "PeriodoMensileId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportClientiMese_AziendaId_ClienteId",
                table: "ReportClientiMese",
                columns: new[] { "AziendaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportClientiMese_AziendaId_PeriodoMensileId",
                table: "ReportClientiMese",
                columns: new[] { "AziendaId", "PeriodoMensileId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportClientiMese_PeriodoMensileId_ClienteId",
                table: "ReportClientiMese",
                columns: new[] { "PeriodoMensileId", "ClienteId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RegistriPeriodi");

            migrationBuilder.DropTable(
                name: "ReportClientiMese");

            migrationBuilder.DropTable(
                name: "PeriodiMensili");
        }
    }
}
