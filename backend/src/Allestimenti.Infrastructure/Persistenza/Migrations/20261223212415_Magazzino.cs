using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Magazzino : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MovimentiMagazzino",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    CostoUnitario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    Valore = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    CommessaId = table.Column<int>(type: "integer", nullable: true),
                    StornoDiId = table.Column<int>(type: "integer", nullable: true),
                    CostoMedioDopo = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    GiacenzaDopo = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Causale = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ChiaveClient = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentiMagazzino", x => x.Id);
                    table.UniqueConstraint("AK_MovimentiMagazzino_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_MovimentiMagazzino_Causale", "\"Tipo\" <> 4 OR \"Causale\" IS NOT NULL");
                    table.CheckConstraint("CK_MovimentiMagazzino_Commessa", "\"Tipo\" NOT IN (2, 3) OR \"CommessaId\" IS NOT NULL");
                    table.CheckConstraint("CK_MovimentiMagazzino_Storno", "(\"Tipo\" = 5) = (\"StornoDiId\" IS NOT NULL)");
                    table.CheckConstraint("CK_MovimentiMagazzino_Tipo", "\"Tipo\" IN (1, 2, 3, 4, 5)");
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_Articoli_AziendaId_ArticoloId",
                        columns: x => new { x.AziendaId, x.ArticoloId },
                        principalTable: "Articoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentiMagazzino_MovimentiMagazzino_AziendaId_StornoDiId",
                        columns: x => new { x.AziendaId, x.StornoDiId },
                        principalTable: "MovimentiMagazzino",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaldiMagazzino",
                columns: table => new
                {
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Giacenza = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    CostoMedio = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaldiMagazzino", x => x.ArticoloId);
                    table.ForeignKey(
                        name: "FK_SaldiMagazzino_Articoli_AziendaId_ArticoloId",
                        columns: x => new { x.AziendaId, x.ArticoloId },
                        principalTable: "Articoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaldiMagazzino_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_ArticoloId_Data",
                table: "MovimentiMagazzino",
                columns: new[] { "ArticoloId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_AziendaId_ArticoloId",
                table: "MovimentiMagazzino",
                columns: new[] { "AziendaId", "ArticoloId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_AziendaId_ChiaveClient",
                table: "MovimentiMagazzino",
                columns: new[] { "AziendaId", "ChiaveClient" },
                unique: true,
                filter: "\"ChiaveClient\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_AziendaId_CommessaId",
                table: "MovimentiMagazzino",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_AziendaId_Data",
                table: "MovimentiMagazzino",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_AziendaId_StornoDiId",
                table: "MovimentiMagazzino",
                columns: new[] { "AziendaId", "StornoDiId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_CommessaId",
                table: "MovimentiMagazzino",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_CreatoDaId",
                table: "MovimentiMagazzino",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_ModificatoDaId",
                table: "MovimentiMagazzino",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentiMagazzino_StornoDiId",
                table: "MovimentiMagazzino",
                column: "StornoDiId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaldiMagazzino_AziendaId_ArticoloId",
                table: "SaldiMagazzino",
                columns: new[] { "AziendaId", "ArticoloId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimentiMagazzino");

            migrationBuilder.DropTable(
                name: "SaldiMagazzino");
        }
    }
}
