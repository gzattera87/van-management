using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class DistinteBase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DistinteBase",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    Versione = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AttivataIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DistinteBase", x => x.Id);
                    table.CheckConstraint("CK_DistinteBase_Stato", "\"Stato\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_DistinteBase_Articoli_AziendaId_ArticoloId",
                        columns: x => new { x.AziendaId, x.ArticoloId },
                        principalTable: "Articoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistinteBase_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistinteBase_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DistinteBase_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FasiDistinta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DistintaBaseId = table.Column<int>(type: "integer", nullable: false),
                    TipoLavorazioneId = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FasiDistinta", x => x.Id);
                    table.CheckConstraint("CK_FasiDistinta_Minuti", "\"Minuti\" > 0");
                    table.ForeignKey(
                        name: "FK_FasiDistinta_DistinteBase_DistintaBaseId",
                        column: x => x.DistintaBaseId,
                        principalTable: "DistinteBase",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FasiDistinta_TipiLavorazione_TipoLavorazioneId",
                        column: x => x.TipoLavorazioneId,
                        principalTable: "TipiLavorazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RigheDistinta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DistintaBaseId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    ScartoPercento = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RigheDistinta", x => x.Id);
                    table.CheckConstraint("CK_RigheDistinta_Valori", "\"Quantita\" > 0 AND \"ScartoPercento\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_RigheDistinta_Articoli_ArticoloId",
                        column: x => x.ArticoloId,
                        principalTable: "Articoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheDistinta_DistinteBase_DistintaBaseId",
                        column: x => x.DistintaBaseId,
                        principalTable: "DistinteBase",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DistinteBase_ArticoloId_Versione",
                table: "DistinteBase",
                columns: new[] { "ArticoloId", "Versione" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DistinteBase_AziendaId_ArticoloId",
                table: "DistinteBase",
                columns: new[] { "AziendaId", "ArticoloId" });

            migrationBuilder.CreateIndex(
                name: "IX_DistinteBase_CreatoDaId",
                table: "DistinteBase",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_DistinteBase_ModificatoDaId",
                table: "DistinteBase",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_DistinteBase_Attiva",
                table: "DistinteBase",
                column: "ArticoloId",
                unique: true,
                filter: "\"Stato\" = 2");

            migrationBuilder.CreateIndex(
                name: "UX_DistinteBase_Bozza",
                table: "DistinteBase",
                column: "ArticoloId",
                unique: true,
                filter: "\"Stato\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_FasiDistinta_DistintaBaseId",
                table: "FasiDistinta",
                column: "DistintaBaseId");

            migrationBuilder.CreateIndex(
                name: "IX_FasiDistinta_TipoLavorazioneId",
                table: "FasiDistinta",
                column: "TipoLavorazioneId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheDistinta_ArticoloId",
                table: "RigheDistinta",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheDistinta_DistintaBaseId",
                table: "RigheDistinta",
                column: "DistintaBaseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FasiDistinta");

            migrationBuilder.DropTable(
                name: "RigheDistinta");

            migrationBuilder.DropTable(
                name: "DistinteBase");
        }
    }
}
