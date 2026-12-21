using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Ore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Assenze",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    GiornataIntera = table.Column<bool>(type: "boolean", nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assenze", x => x.Id);
                    table.CheckConstraint("CK_Assenze_Minuti", "(\"GiornataIntera\" AND \"Minuti\" IS NULL) OR (NOT \"GiornataIntera\" AND \"Minuti\" > 0)");
                    table.CheckConstraint("CK_Assenze_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5)");
                    table.ForeignKey(
                        name: "FK_Assenze_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assenze_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assenze_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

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
                    AnomalieIgnorate = table.Column<List<string>>(type: "text[]", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodiMensili", x => x.Id);
                    table.CheckConstraint("CK_PeriodiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_PeriodiMensili_Stato", "\"Stato\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_PeriodiMensili_Dipendenti_ChiusoDaId",
                        column: x => x.ChiusoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistrazioniOre",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: true),
                    FaseId = table.Column<int>(type: "integer", nullable: true),
                    TipoLavorazioneId = table.Column<int>(type: "integer", nullable: true),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChiaveClient = table.Column<Guid>(type: "uuid", nullable: true),
                    CostoOrarioApplicato = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegistrazioniOre", x => x.Id);
                    table.CheckConstraint("CK_RegistrazioniOre_Fase", "\"FaseId\" IS NULL OR \"CommessaId\" IS NOT NULL");
                    table.CheckConstraint("CK_RegistrazioniOre_Minuti", "\"Minuti\" > 0");
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_FasiCommessa_FaseId",
                        column: x => x.FaseId,
                        principalTable: "FasiCommessa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistrazioniOre_TipiLavorazione_AziendaId_TipoLavorazioneId",
                        columns: x => new { x.AziendaId, x.TipoLavorazioneId },
                        principalTable: "TipiLavorazione",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegistriPeriodo",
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
                    table.PrimaryKey("PK_RegistriPeriodo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegistriPeriodo_Dipendenti_DipendenteId",
                        column: x => x.DipendenteId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegistriPeriodo_PeriodiMensili_PeriodoMensileId",
                        column: x => x.PeriodoMensileId,
                        principalTable: "PeriodiMensili",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_AziendaId_Data",
                table: "Assenze",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_AziendaId_DipendenteId",
                table: "Assenze",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_CreatoDaId",
                table: "Assenze",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_DipendenteId_Data",
                table: "Assenze",
                columns: new[] { "DipendenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_ModificatoDaId",
                table: "Assenze",
                column: "ModificatoDaId");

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
                name: "IX_RegistrazioniOre_AziendaId_ChiaveClient",
                table: "RegistrazioniOre",
                columns: new[] { "AziendaId", "ChiaveClient" },
                unique: true,
                filter: "\"ChiaveClient\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_AziendaId_CommessaId",
                table: "RegistrazioniOre",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_AziendaId_Data",
                table: "RegistrazioniOre",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_AziendaId_DipendenteId",
                table: "RegistrazioniOre",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_AziendaId_TipoLavorazioneId",
                table: "RegistrazioniOre",
                columns: new[] { "AziendaId", "TipoLavorazioneId" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_CommessaId",
                table: "RegistrazioniOre",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_CreatoDaId",
                table: "RegistrazioniOre",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_DipendenteId_Data",
                table: "RegistrazioniOre",
                columns: new[] { "DipendenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_FaseId",
                table: "RegistrazioniOre",
                column: "FaseId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_ModificatoDaId",
                table: "RegistrazioniOre",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistriPeriodo_DipendenteId",
                table: "RegistriPeriodo",
                column: "DipendenteId");

            migrationBuilder.CreateIndex(
                name: "IX_RegistriPeriodo_PeriodoMensileId",
                table: "RegistriPeriodo",
                column: "PeriodoMensileId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Assenze");

            migrationBuilder.DropTable(
                name: "RegistrazioniOre");

            migrationBuilder.DropTable(
                name: "RegistriPeriodo");

            migrationBuilder.DropTable(
                name: "PeriodiMensili");
        }
    }
}
