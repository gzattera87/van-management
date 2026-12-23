using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Consuntivi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ConsuntiviCommessa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    Chiuso = table.Column<bool>(type: "boolean", nullable: false),
                    ChiusoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ChiusoDaId = table.Column<int>(type: "integer", nullable: false),
                    Ricavo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoManodopera = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoManodoperaStandard = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoMateriali = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoAltro = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    Parziale = table.Column<bool>(type: "boolean", nullable: false),
                    ParzialeStandard = table.Column<bool>(type: "boolean", nullable: false),
                    Mancanze = table.Column<List<string>>(type: "text[]", nullable: false),
                    MancanzeStandard = table.Column<List<string>>(type: "text[]", nullable: false),
                    RiapertoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    RiapertoDaId = table.Column<int>(type: "integer", nullable: true),
                    MotivoRiapertura = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConsuntiviCommessa", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ConsuntiviCommessa_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsuntiviCommessa_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsuntiviCommessa_Dipendenti_ChiusoDaId",
                        column: x => x.ChiusoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConsuntiviCommessa_Dipendenti_RiapertoDaId",
                        column: x => x.RiapertoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CostiCommessa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    FornitoreId = table.Column<int>(type: "integer", nullable: true),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Riferimento = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostiCommessa", x => x.Id);
                    table.CheckConstraint("CK_CostiCommessa_Importo", "\"Importo\" > 0");
                    table.CheckConstraint("CK_CostiCommessa_Tipo", "\"Tipo\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_CostiCommessa_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiCommessa_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiCommessa_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiCommessa_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiCommessa_Soggetti_AziendaId_FornitoreId",
                        columns: x => new { x.AziendaId, x.FornitoreId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConsuntiviCommessa_AziendaId_CommessaId",
                table: "ConsuntiviCommessa",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConsuntiviCommessa_ChiusoDaId",
                table: "ConsuntiviCommessa",
                column: "ChiusoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ConsuntiviCommessa_CommessaId",
                table: "ConsuntiviCommessa",
                column: "CommessaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConsuntiviCommessa_RiapertoDaId",
                table: "ConsuntiviCommessa",
                column: "RiapertoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_AziendaId_CommessaId",
                table: "CostiCommessa",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_AziendaId_FornitoreId",
                table: "CostiCommessa",
                columns: new[] { "AziendaId", "FornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_CommessaId",
                table: "CostiCommessa",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_CreatoDaId",
                table: "CostiCommessa",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_ModificatoDaId",
                table: "CostiCommessa",
                column: "ModificatoDaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConsuntiviCommessa");

            migrationBuilder.DropTable(
                name: "CostiCommessa");
        }
    }
}
