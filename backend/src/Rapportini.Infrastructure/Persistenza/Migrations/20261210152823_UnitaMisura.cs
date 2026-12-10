using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <summary>
    /// Anagrafica delle unità di misura: le sigle scritte nelle attrezzature diventano righe di "UnitaMisura" (una per
    /// azienda, unificando maiuscole e spazi) e la colonna di testo è sostituita dal riferimento.
    /// </summary>
    public partial class UnitaMisura : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UnitaMisura",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Sigla = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Sistema = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitaMisura", x => x.Id);
                    table.UniqueConstraint("AK_UnitaMisura_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_UnitaMisura_Sistema", "NOT \"Sistema\" OR (\"Attivo\" AND \"Sigla\" = 'h')");
                    table.ForeignKey(
                        name: "FK_UnitaMisura_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_UnitaMisura_AziendaId_Sigla"
                    ON "UnitaMisura" ("AziendaId", lower("Sigla")) WHERE "Attivo";
                CREATE UNIQUE INDEX "UX_UnitaMisura_Sistema" ON "UnitaMisura" ("AziendaId") WHERE "Sistema";
                """);

            // Unità delle ore per ogni azienda.
            migrationBuilder.Sql("""
                INSERT INTO "UnitaMisura" ("AziendaId", "Sigla", "Descrizione", "Ordine", "Sistema", "CreatoIl", "ModificatoIl")
                SELECT "Id", 'h', 'ore', 0, true, now(), now() FROM "Aziende";
                """);

            // Unità già scritte nelle attrezzature: la grafia è quella dell'attrezzatura più vecchia del gruppo.
            migrationBuilder.Sql("""
                INSERT INTO "UnitaMisura" ("AziendaId", "Sigla", "Ordine", "CreatoIl", "ModificatoIl")
                SELECT "AziendaId", "Sigla", row_number() OVER (PARTITION BY "AziendaId" ORDER BY "PrimoId"), now(), now()
                FROM (
                    SELECT DISTINCT ON ("AziendaId", lower(trim("UnitaMisura")))
                           "AziendaId", trim("UnitaMisura") AS "Sigla", "Id" AS "PrimoId"
                    FROM "Attrezzature"
                    WHERE "TipoCosto" = 2 AND lower(trim("UnitaMisura")) <> 'h'
                    ORDER BY "AziendaId", lower(trim("UnitaMisura")), "Id"
                ) AS usate;
                """);

            // Unità iniziali non ancora presenti, in coda.
            migrationBuilder.Sql("""
                INSERT INTO "UnitaMisura" ("AziendaId", "Sigla", "Descrizione", "Ordine", "CreatoIl", "ModificatoIl")
                SELECT a."Id", i.sigla, i.descrizione,
                       (SELECT max(u."Ordine") FROM "UnitaMisura" u WHERE u."AziendaId" = a."Id")
                           + row_number() OVER (PARTITION BY a."Id" ORDER BY i.posizione),
                       now(), now()
                FROM "Aziende" a
                CROSS JOIN (VALUES
                    (1, 'pz', 'pezzo'), (2, 'sacco', NULL), (3, 'viaggio', NULL), (4, 'm³', 'metro cubo'),
                    (5, 'kg', 'chilogrammo'), (6, 'l', 'litro'), (7, 'm', 'metro')
                ) AS i(posizione, sigla, descrizione)
                WHERE NOT EXISTS (
                    SELECT 1 FROM "UnitaMisura" u WHERE u."AziendaId" = a."Id" AND lower(u."Sigla") = i.sigla);
                """);

            migrationBuilder.AddColumn<int>(
                name: "UnitaMisuraId",
                table: "Attrezzature",
                type: "integer",
                nullable: true);

            // Le orarie (e le eventuali unitarie scritte "h") vanno sull'unità di sistema, che ha sigla "h".
            migrationBuilder.Sql("""
                UPDATE "Attrezzature" a SET "UnitaMisuraId" = u."Id"
                FROM "UnitaMisura" u
                WHERE u."AziendaId" = a."AziendaId"
                  AND lower(u."Sigla") = CASE WHEN a."TipoCosto" = 1 THEN 'h' ELSE lower(trim(a."UnitaMisura")) END;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "UnitaMisuraId",
                table: "Attrezzature",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Attrezzature_AziendaId_UnitaMisuraId",
                table: "Attrezzature",
                columns: new[] { "AziendaId", "UnitaMisuraId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Attrezzature_UnitaMisura_AziendaId_UnitaMisuraId",
                table: "Attrezzature",
                columns: new[] { "AziendaId", "UnitaMisuraId" },
                principalTable: "UnitaMisura",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Attrezzature_UnitaOraria",
                table: "Attrezzature");

            migrationBuilder.DropColumn(
                name: "UnitaMisura",
                table: "Attrezzature");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UnitaMisura",
                table: "Attrezzature",
                type: "character varying(15)",
                maxLength: 15,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Attrezzature" a SET "UnitaMisura" = u."Sigla"
                FROM "UnitaMisura" u WHERE u."Id" = a."UnitaMisuraId";
                """);

            migrationBuilder.AlterColumn<string>(
                name: "UnitaMisura",
                table: "Attrezzature",
                type: "character varying(15)",
                maxLength: 15,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(15)",
                oldMaxLength: 15,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Attrezzature_UnitaOraria",
                table: "Attrezzature",
                sql: "\"TipoCosto\" <> 1 OR \"UnitaMisura\" = 'h'");

            migrationBuilder.DropForeignKey(
                name: "FK_Attrezzature_UnitaMisura_AziendaId_UnitaMisuraId",
                table: "Attrezzature");

            migrationBuilder.DropIndex(
                name: "IX_Attrezzature_AziendaId_UnitaMisuraId",
                table: "Attrezzature");

            migrationBuilder.DropColumn(
                name: "UnitaMisuraId",
                table: "Attrezzature");

            migrationBuilder.DropTable(
                name: "UnitaMisura");
        }
    }
}
