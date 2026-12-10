using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class AddPianificazione : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TokenCalendario",
                table: "Dipendenti",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LavoriPianificati",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    OraInizio = table.Column<TimeOnly>(type: "time", nullable: true),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    IndirizzoClienteId = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    Sequenza = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: false),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LavoriPianificati", x => x.Id);
                    table.UniqueConstraint("AK_LavoriPianificati_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_LavoriPianificati_Sequenza", "\"Sequenza\" >= 0");
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_IndirizziClienti_AziendaId_ClienteId_Indi~",
                        columns: x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId },
                        principalTable: "IndirizziClienti",
                        principalColumns: new[] { "AziendaId", "ClienteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LavoriPianificatiAttivita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LavoroPianificatoId = table.Column<int>(type: "integer", nullable: false),
                    TipoAttivitaId = table.Column<int>(type: "integer", nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LavoriPianificatiAttivita", x => x.Id);
                    table.CheckConstraint("CK_LavoriPianificatiAttivita_Minuti", "\"Minuti\" IS NULL OR \"Minuti\" > 0");
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiAttivita_LavoriPianificati_LavoroPianifica~",
                        column: x => x.LavoroPianificatoId,
                        principalTable: "LavoriPianificati",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiAttivita_TipiAttivita_TipoAttivitaId",
                        column: x => x.TipoAttivitaId,
                        principalTable: "TipiAttivita",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LavoriPianificatiDipendenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    LavoroPianificatoId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    InterventoId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LavoriPianificatiDipendenti", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiDipendenti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiDipendenti_Dipendenti_AziendaId_Dipendente~",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiDipendenti_Interventi_InterventoId",
                        column: x => x.InterventoId,
                        principalTable: "Interventi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LavoriPianificatiDipendenti_LavoriPianificati_AziendaId_Lav~",
                        columns: x => new { x.AziendaId, x.LavoroPianificatoId },
                        principalTable: "LavoriPianificati",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_TokenCalendario",
                table: "Dipendenti",
                column: "TokenCalendario",
                unique: true,
                filter: "\"TokenCalendario\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_ClienteId",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_ClienteId_IndirizzoClienteId",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "ClienteId", "IndirizzoClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_Data",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_CreatoDaId",
                table: "LavoriPianificati",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_ModificatoDaId",
                table: "LavoriPianificati",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiAttivita_LavoroPianificatoId",
                table: "LavoriPianificatiAttivita",
                column: "LavoroPianificatoId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiAttivita_TipoAttivitaId",
                table: "LavoriPianificatiAttivita",
                column: "TipoAttivitaId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiDipendenti_AziendaId_DipendenteId",
                table: "LavoriPianificatiDipendenti",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiDipendenti_AziendaId_LavoroPianificatoId",
                table: "LavoriPianificatiDipendenti",
                columns: new[] { "AziendaId", "LavoroPianificatoId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiDipendenti_InterventoId",
                table: "LavoriPianificatiDipendenti",
                column: "InterventoId",
                unique: true,
                filter: "\"InterventoId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificatiDipendenti_LavoroPianificatoId_DipendenteId",
                table: "LavoriPianificatiDipendenti",
                columns: new[] { "LavoroPianificatoId", "DipendenteId" },
                unique: true);

            // EF non esprime ON UPDATE: come per gli interventi, l'unione di clienti cambia ClienteId degli indirizzi e i
            // lavori pianificati devono seguirli.
            migrationBuilder.Sql("""
                ALTER TABLE "LavoriPianificati" DROP CONSTRAINT "FK_LavoriPianificati_IndirizziClienti_AziendaId_ClienteId_Indi~";
                ALTER TABLE "LavoriPianificati" ADD CONSTRAINT "FK_LavoriPianificati_IndirizziClienti_AziendaId_ClienteId_Indi~"
                    FOREIGN KEY ("AziendaId", "ClienteId", "IndirizzoClienteId")
                    REFERENCES "IndirizziClienti" ("AziendaId", "ClienteId", "Id")
                    ON DELETE RESTRICT ON UPDATE CASCADE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LavoriPianificatiAttivita");

            migrationBuilder.DropTable(
                name: "LavoriPianificatiDipendenti");

            migrationBuilder.DropTable(
                name: "LavoriPianificati");

            migrationBuilder.DropIndex(
                name: "IX_Dipendenti_TokenCalendario",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "TokenCalendario",
                table: "Dipendenti");
        }
    }
}
