using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Scadenzario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "SoggettoId",
                table: "Scadenze",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "CreatoDaId",
                table: "Scadenze",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FatturaFornitoreId",
                table: "Scadenze",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModificatoDaId",
                table: "Scadenze",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "Scadenze",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SerieId",
                table: "Scadenze",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "SollecitataIl",
                table: "Scadenze",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "FattureFornitore",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    FornitoreId = table.Column<int>(type: "integer", nullable: false),
                    TipoDocumento = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    Numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Imponibile = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Totale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ChiaveXml = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    OrdineId = table.Column<int>(type: "integer", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FattureFornitore", x => x.Id);
                    table.UniqueConstraint("AK_FattureFornitore_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.ForeignKey(
                        name: "FK_FattureFornitore_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FattureFornitore_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FattureFornitore_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FattureFornitore_OrdiniFornitore_AziendaId_OrdineId",
                        columns: x => new { x.AziendaId, x.OrdineId },
                        principalTable: "OrdiniFornitore",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FattureFornitore_Soggetti_AziendaId_FornitoreId",
                        columns: x => new { x.AziendaId, x.FornitoreId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Pagamenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ScadenzaId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Metodo = table.Column<short>(type: "smallint", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CompensazioneId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pagamenti", x => x.Id);
                    table.CheckConstraint("CK_Pagamenti_Importo", "\"Importo\" <> 0");
                    table.CheckConstraint("CK_Pagamenti_Metodo", "\"Metodo\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_Pagamenti_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pagamenti_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Pagamenti_Scadenze_ScadenzaId",
                        column: x => x.ScadenzaId,
                        principalTable: "Scadenze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_AziendaId_FatturaFornitoreId",
                table: "Scadenze",
                columns: new[] { "AziendaId", "FatturaFornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_CreatoDaId",
                table: "Scadenze",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_FatturaFornitoreId",
                table: "Scadenze",
                column: "FatturaFornitoreId");

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_ModificatoDaId",
                table: "Scadenze",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_SerieId",
                table: "Scadenze",
                column: "SerieId",
                filter: "\"SerieId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Scadenze_Origine",
                table: "Scadenze",
                sql: "\"FatturaId\" IS NULL OR \"FatturaFornitoreId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FattureFornitore_AziendaId_Data",
                table: "FattureFornitore",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_FattureFornitore_AziendaId_FornitoreId_Numero_Data",
                table: "FattureFornitore",
                columns: new[] { "AziendaId", "FornitoreId", "Numero", "Data" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FattureFornitore_AziendaId_OrdineId",
                table: "FattureFornitore",
                columns: new[] { "AziendaId", "OrdineId" });

            migrationBuilder.CreateIndex(
                name: "IX_FattureFornitore_CreatoDaId",
                table: "FattureFornitore",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_FattureFornitore_ModificatoDaId",
                table: "FattureFornitore",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamenti_CompensazioneId",
                table: "Pagamenti",
                column: "CompensazioneId",
                filter: "\"CompensazioneId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamenti_CreatoDaId",
                table: "Pagamenti",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamenti_Data",
                table: "Pagamenti",
                column: "Data");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamenti_ModificatoDaId",
                table: "Pagamenti",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamenti_ScadenzaId",
                table: "Pagamenti",
                column: "ScadenzaId");

            migrationBuilder.AddForeignKey(
                name: "FK_Scadenze_Dipendenti_CreatoDaId",
                table: "Scadenze",
                column: "CreatoDaId",
                principalTable: "Dipendenti",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Scadenze_Dipendenti_ModificatoDaId",
                table: "Scadenze",
                column: "ModificatoDaId",
                principalTable: "Dipendenti",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Scadenze_FattureFornitore_AziendaId_FatturaFornitoreId",
                table: "Scadenze",
                columns: new[] { "AziendaId", "FatturaFornitoreId" },
                principalTable: "FattureFornitore",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            // Le scadenze emesse prima di questa migration non riportavano il numero della fattura.
            migrationBuilder.Sql("""
                UPDATE "Scadenze" s SET "Descrizione" = s."Descrizione" || ' ' || f."NumeroStampato"
                FROM "Fatture" f
                WHERE f."Id" = s."FatturaId" AND f."NumeroStampato" IS NOT NULL
                    AND s."Descrizione" IN ('Fattura', 'Nota di credito');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Scadenze_Dipendenti_CreatoDaId",
                table: "Scadenze");

            migrationBuilder.DropForeignKey(
                name: "FK_Scadenze_Dipendenti_ModificatoDaId",
                table: "Scadenze");

            migrationBuilder.DropForeignKey(
                name: "FK_Scadenze_FattureFornitore_AziendaId_FatturaFornitoreId",
                table: "Scadenze");

            migrationBuilder.DropTable(
                name: "FattureFornitore");

            migrationBuilder.DropTable(
                name: "Pagamenti");

            migrationBuilder.DropIndex(
                name: "IX_Scadenze_AziendaId_FatturaFornitoreId",
                table: "Scadenze");

            migrationBuilder.DropIndex(
                name: "IX_Scadenze_CreatoDaId",
                table: "Scadenze");

            migrationBuilder.DropIndex(
                name: "IX_Scadenze_FatturaFornitoreId",
                table: "Scadenze");

            migrationBuilder.DropIndex(
                name: "IX_Scadenze_ModificatoDaId",
                table: "Scadenze");

            migrationBuilder.DropIndex(
                name: "IX_Scadenze_SerieId",
                table: "Scadenze");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Scadenze_Origine",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "CreatoDaId",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "FatturaFornitoreId",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "ModificatoDaId",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "SerieId",
                table: "Scadenze");

            migrationBuilder.DropColumn(
                name: "SollecitataIl",
                table: "Scadenze");

            migrationBuilder.AlterColumn<int>(
                name: "SoggettoId",
                table: "Scadenze",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);
        }
    }
}
