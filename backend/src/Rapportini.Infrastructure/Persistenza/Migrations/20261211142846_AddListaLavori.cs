using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class AddListaLavori : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LavoroDaFareId",
                table: "LavoriPianificati",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LavoriDaFare",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    TipoAttivitaId = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    IndirizzoClienteId = table.Column<int>(type: "integer", nullable: false),
                    DipendentePreferitoId = table.Column<int>(type: "integer", nullable: true),
                    StimaMinuti = table.Column<int>(type: "integer", nullable: false),
                    NonPrimaDel = table.Column<DateOnly>(type: "date", nullable: true),
                    EntroIl = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Chiuso = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ChiusoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: false),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LavoriDaFare", x => x.Id);
                    table.UniqueConstraint("AK_LavoriDaFare_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_LavoriDaFare_Date", "\"EntroIl\" IS NULL OR \"NonPrimaDel\" IS NULL OR \"EntroIl\" >= \"NonPrimaDel\"");
                    table.CheckConstraint("CK_LavoriDaFare_StimaMinuti", "\"StimaMinuti\" > 0");
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_Dipendenti_AziendaId_DipendentePreferitoId",
                        columns: x => new { x.AziendaId, x.DipendentePreferitoId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_IndirizziClienti_AziendaId_ClienteId_Indirizzo~",
                        columns: x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId },
                        principalTable: "IndirizziClienti",
                        principalColumns: new[] { "AziendaId", "ClienteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriDaFare_TipiAttivita_AziendaId_TipoAttivitaId",
                        columns: x => new { x.AziendaId, x.TipoAttivitaId },
                        principalTable: "TipiAttivita",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_LavoroDaFareId",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "LavoroDaFareId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_AziendaId_Chiuso_EntroIl",
                table: "LavoriDaFare",
                columns: new[] { "AziendaId", "Chiuso", "EntroIl" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_AziendaId_ClienteId_IndirizzoClienteId",
                table: "LavoriDaFare",
                columns: new[] { "AziendaId", "ClienteId", "IndirizzoClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_AziendaId_DipendentePreferitoId",
                table: "LavoriDaFare",
                columns: new[] { "AziendaId", "DipendentePreferitoId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_AziendaId_TipoAttivitaId",
                table: "LavoriDaFare",
                columns: new[] { "AziendaId", "TipoAttivitaId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_CreatoDaId",
                table: "LavoriDaFare",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriDaFare_ModificatoDaId",
                table: "LavoriDaFare",
                column: "ModificatoDaId");

            migrationBuilder.AddForeignKey(
                name: "FK_LavoriPianificati_LavoriDaFare_AziendaId_LavoroDaFareId",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "LavoroDaFareId" },
                principalTable: "LavoriDaFare",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            // EF non esprime ON UPDATE: come per la pianificazione, l'unione di clienti cambia ClienteId degli indirizzi e
            // le voci della lista lavori devono seguirli.
            migrationBuilder.Sql("""
                ALTER TABLE "LavoriDaFare" DROP CONSTRAINT "FK_LavoriDaFare_IndirizziClienti_AziendaId_ClienteId_Indirizzo~";
                ALTER TABLE "LavoriDaFare" ADD CONSTRAINT "FK_LavoriDaFare_IndirizziClienti_AziendaId_ClienteId_Indirizzo~"
                    FOREIGN KEY ("AziendaId", "ClienteId", "IndirizzoClienteId")
                    REFERENCES "IndirizziClienti" ("AziendaId", "ClienteId", "Id")
                    ON DELETE RESTRICT ON UPDATE CASCADE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_LavoriPianificati_LavoriDaFare_AziendaId_LavoroDaFareId",
                table: "LavoriPianificati");

            migrationBuilder.DropTable(
                name: "LavoriDaFare");

            migrationBuilder.DropIndex(
                name: "IX_LavoriPianificati_AziendaId_LavoroDaFareId",
                table: "LavoriPianificati");

            migrationBuilder.DropColumn(
                name: "LavoroDaFareId",
                table: "LavoriPianificati");
        }
    }
}
