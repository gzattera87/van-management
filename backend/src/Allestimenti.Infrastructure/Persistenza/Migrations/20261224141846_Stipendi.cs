using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Stipendi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CompensiMensili",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Mese = table.Column<short>(type: "smallint", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Netto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Lordo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    CostoAzienda = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    PagatoIl = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompensiMensili", x => x.Id);
                    table.CheckConstraint("CK_CompensiMensili_Importi", "\"Tipo\" = 4 OR ((\"Lordo\" IS NULL OR \"Lordo\" >= \"Netto\") AND (\"CostoAzienda\" IS NULL OR \"CostoAzienda\" >= COALESCE(\"Lordo\", \"Netto\")))");
                    table.CheckConstraint("CK_CompensiMensili_Mese", "\"Mese\" BETWEEN 1 AND 12");
                    table.CheckConstraint("CK_CompensiMensili_Tipo", "\"Tipo\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_CompensiMensili_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompensiMensili_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompensiMensili_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompensiMensili_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CompensiMensili_AziendaId_Anno_Mese",
                table: "CompensiMensili",
                columns: new[] { "AziendaId", "Anno", "Mese" });

            migrationBuilder.CreateIndex(
                name: "IX_CompensiMensili_AziendaId_DipendenteId",
                table: "CompensiMensili",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_CompensiMensili_CreatoDaId",
                table: "CompensiMensili",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CompensiMensili_DipendenteId_Anno_Mese_Tipo",
                table: "CompensiMensili",
                columns: new[] { "DipendenteId", "Anno", "Mese", "Tipo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompensiMensili_ModificatoDaId",
                table: "CompensiMensili",
                column: "ModificatoDaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CompensiMensili");
        }
    }
}
