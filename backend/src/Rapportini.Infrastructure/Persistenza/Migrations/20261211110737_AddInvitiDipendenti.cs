using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class AddInvitiDipendenti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InvitiDipendenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Codice = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ScadeIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    UsatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    UsatoDaUtenteId = table.Column<int>(type: "integer", nullable: true),
                    RevocatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitiDipendenti", x => x.Id);
                    table.CheckConstraint("CK_InvitoDipendente_Uso", "(\"UsatoIl\" IS NULL) = (\"UsatoDaUtenteId\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_InvitiDipendenti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvitiDipendenti_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InvitiDipendenti_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvitiDipendenti_Utenti_UsatoDaUtenteId",
                        column: x => x.UsatoDaUtenteId,
                        principalTable: "Utenti",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvitiDipendenti_AziendaId_DipendenteId",
                table: "InvitiDipendenti",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_InvitiDipendenti_Codice",
                table: "InvitiDipendenti",
                column: "Codice",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvitiDipendenti_CreatoDaId",
                table: "InvitiDipendenti",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_InvitiDipendenti_UsatoDaUtenteId",
                table: "InvitiDipendenti",
                column: "UsatoDaUtenteId");

            migrationBuilder.CreateIndex(
                name: "UX_InvitiDipendenti_Aperto",
                table: "InvitiDipendenti",
                column: "DipendenteId",
                unique: true,
                filter: "\"UsatoIl\" IS NULL AND \"RevocatoIl\" IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvitiDipendenti");
        }
    }
}
