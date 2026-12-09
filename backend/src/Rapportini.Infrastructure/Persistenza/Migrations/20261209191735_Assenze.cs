using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Assenze : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OreGiornata",
                table: "Aziende",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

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
                    CreatoDaId = table.Column<int>(type: "integer", nullable: false),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assenze", x => x.Id);
                    table.CheckConstraint("CK_Assenze_Minuti", "(\"GiornataIntera\" AND \"Minuti\" IS NULL) OR (NOT \"GiornataIntera\" AND \"Minuti\" > 0)");
                    table.CheckConstraint("CK_Assenze_Tipo", "\"Tipo\" BETWEEN 1 AND 6");
                    table.ForeignKey(
                        name: "FK_Assenze_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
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

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_OreGiornata",
                table: "Aziende",
                sql: "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_AziendaId_DipendenteId_Data",
                table: "Assenze",
                columns: new[] { "AziendaId", "DipendenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_CreatoDaId",
                table: "Assenze",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Assenze_ModificatoDaId",
                table: "Assenze",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_Assenze_GiornataIntera",
                table: "Assenze",
                columns: new[] { "DipendenteId", "Data" },
                unique: true,
                filter: "\"GiornataIntera\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Assenze");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_OreGiornata",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "OreGiornata",
                table: "Aziende");
        }
    }
}
