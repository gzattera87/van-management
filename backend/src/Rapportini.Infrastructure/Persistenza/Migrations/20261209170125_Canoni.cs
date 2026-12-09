using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Canoni : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ReportClientiMese_Importi",
                table: "ReportClientiMese");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.AddColumn<bool>(
                name: "CanoneModificato",
                table: "ReportClientiMese",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ContrattoCanoneId",
                table: "ReportClientiMese",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ImportoCanone",
                table: "ReportClientiMese",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ImportoExtra",
                table: "ReportClientiMese",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ValoreConsuntivoCompreso",
                table: "ReportClientiMese",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ContrattiCanone",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    ImportoMensile = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Dal = table.Column<DateOnly>(type: "date", nullable: false),
                    Al = table.Column<DateOnly>(type: "date", nullable: true),
                    ComprendeTrasferte = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ComprendeAttrezzature = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContrattiCanone", x => x.Id);
                    table.UniqueConstraint("AK_ContrattiCanone_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_ContrattiCanone_Importo", "\"ImportoMensile\" > 0");
                    table.CheckConstraint("CK_ContrattiCanone_Periodo", "\"Al\" IS NULL OR \"Al\" >= \"Dal\"");
                    table.ForeignKey(
                        name: "FK_ContrattiCanone_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContrattiCanone_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContrattiCanoneAttivita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ContrattoCanoneId = table.Column<int>(type: "integer", nullable: false),
                    TipoAttivitaId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContrattiCanoneAttivita", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContrattiCanoneAttivita_ContrattiCanone_ContrattoCanoneId",
                        column: x => x.ContrattoCanoneId,
                        principalTable: "ContrattiCanone",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ContrattiCanoneAttivita_TipiAttivita_TipoAttivitaId",
                        column: x => x.TipoAttivitaId,
                        principalTable: "TipiAttivita",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReportClientiMese_AziendaId_ContrattoCanoneId",
                table: "ReportClientiMese",
                columns: new[] { "AziendaId", "ContrattoCanoneId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReportClientiMese_Importi",
                table: "ReportClientiMese",
                sql: "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0 AND \"ImportoCanone\" >= 0 AND \"ImportoExtra\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_ContrattiCanone_AziendaId_ClienteId_Dal",
                table: "ContrattiCanone",
                columns: new[] { "AziendaId", "ClienteId", "Dal" });

            // Per un cliente i periodi dei contratti non si sovrappongono (Al NULL = senza fine).
            migrationBuilder.Sql("""
                ALTER TABLE "ContrattiCanone" ADD CONSTRAINT "EX_ContrattiCanone_Periodo"
                    EXCLUDE USING gist ("ClienteId" WITH =, daterange("Dal", "Al", '[]') WITH &&);
                """);

            migrationBuilder.CreateIndex(
                name: "IX_ContrattiCanoneAttivita_ContrattoCanoneId_TipoAttivitaId",
                table: "ContrattiCanoneAttivita",
                columns: new[] { "ContrattoCanoneId", "TipoAttivitaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContrattiCanoneAttivita_TipoAttivitaId",
                table: "ContrattiCanoneAttivita",
                column: "TipoAttivitaId");

            migrationBuilder.AddForeignKey(
                name: "FK_ReportClientiMese_ContrattiCanone_AziendaId_ContrattoCanone~",
                table: "ReportClientiMese",
                columns: new[] { "AziendaId", "ContrattoCanoneId" },
                principalTable: "ContrattiCanone",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReportClientiMese_ContrattiCanone_AziendaId_ContrattoCanone~",
                table: "ReportClientiMese");

            migrationBuilder.DropTable(
                name: "ContrattiCanoneAttivita");

            migrationBuilder.DropTable(
                name: "ContrattiCanone");

            migrationBuilder.DropIndex(
                name: "IX_ReportClientiMese_AziendaId_ContrattoCanoneId",
                table: "ReportClientiMese");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ReportClientiMese_Importi",
                table: "ReportClientiMese");

            migrationBuilder.DropColumn(
                name: "CanoneModificato",
                table: "ReportClientiMese");

            migrationBuilder.DropColumn(
                name: "ContrattoCanoneId",
                table: "ReportClientiMese");

            migrationBuilder.DropColumn(
                name: "ImportoCanone",
                table: "ReportClientiMese");

            migrationBuilder.DropColumn(
                name: "ImportoExtra",
                table: "ReportClientiMese");

            migrationBuilder.DropColumn(
                name: "ValoreConsuntivoCompreso",
                table: "ReportClientiMese");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:btree_gist", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ReportClientiMese_Importi",
                table: "ReportClientiMese",
                sql: "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0");
        }
    }
}
