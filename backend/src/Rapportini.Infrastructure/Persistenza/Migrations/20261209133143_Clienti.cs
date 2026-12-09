using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Clienti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.AddColumn<string>(
                name: "SedeCap",
                table: "Aziende",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SedeComune",
                table: "Aziende",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SedeLatitudine",
                table: "Aziende",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SedeLongitudine",
                table: "Aziende",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SedeModificataIl",
                table: "Aziende",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SedeProvincia",
                table: "Aziende",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SedeVia",
                table: "Aziende",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Clienti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PartitaIva = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    CodiceFiscale = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CodiceSdi = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    Pec = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    AddebitaTrasferta = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    DaVerificare = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clienti", x => x.Id);
                    table.UniqueConstraint("AK_Clienti_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.ForeignKey(
                        name: "FK_Clienti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Clienti_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Clienti_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IndirizziClienti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    Etichetta = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Via = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Cap = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    Comune = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Provincia = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Latitudine = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitudine = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: true),
                    DistanzaKm = table.Column<decimal>(type: "numeric(8,1)", precision: 8, scale: 1, nullable: true),
                    StatoDistanza = table.Column<short>(type: "smallint", nullable: false),
                    DistanzaCalcolataIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    NoteAccesso = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Predefinito = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IndirizziClienti", x => x.Id);
                    table.UniqueConstraint("AK_IndirizziClienti_AziendaId_ClienteId_Id", x => new { x.AziendaId, x.ClienteId, x.Id });
                    table.CheckConstraint("CK_IndirizziClienti_DistanzaKm", "\"DistanzaKm\" >= 0");
                    table.CheckConstraint("CK_IndirizziClienti_Manuale", "\"StatoDistanza\" <> 3 OR \"DistanzaKm\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_IndirizziClienti_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Clienti_AziendaId_Attivo_Nome",
                table: "Clienti",
                columns: new[] { "AziendaId", "Attivo", "Nome" });

            migrationBuilder.CreateIndex(
                name: "IX_Clienti_CreatoDaId",
                table: "Clienti",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Clienti_ModificatoDaId",
                table: "Clienti",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_IndirizziClienti_ClienteId",
                table: "IndirizziClienti",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "UX_IndirizziClienti_Predefinito",
                table: "IndirizziClienti",
                column: "ClienteId",
                unique: true,
                filter: "\"Predefinito\" AND \"Attivo\"");

            // unaccent() è solo STABLE: un involucro IMMUTABLE con il dizionario esplicito permette l'indice.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION public.immutable_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);
            migrationBuilder.Sql("""
                CREATE INDEX "IX_Clienti_NomeTrgm" ON "Clienti"
                USING gin (public.immutable_unaccent(lower("Nome")) gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_Clienti_NomeTrgm\";");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.immutable_unaccent(text);");

            migrationBuilder.DropTable(
                name: "IndirizziClienti");

            migrationBuilder.DropTable(
                name: "Clienti");

            migrationBuilder.DropColumn(
                name: "SedeCap",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeComune",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeLatitudine",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeLongitudine",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeModificataIl",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeProvincia",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SedeVia",
                table: "Aziende");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        }
    }
}
