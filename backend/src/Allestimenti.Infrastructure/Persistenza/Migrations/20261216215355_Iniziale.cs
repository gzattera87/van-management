using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Iniziale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.CreateTable(
                name: "Aziende",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RagioneSociale = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    PartitaIva = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    CodiceFiscale = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    Attiva = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    SedeVia = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    SedeCap = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    SedeComune = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    SedeProvincia = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Pec = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Iban = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: true),
                    NotePiePagina = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ArrotondamentoMinuti = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)15),
                    OreGiornata = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false, defaultValue: 8m),
                    FusoOrario = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "Europe/Rome"),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aziende", x => x.Id);
                    table.CheckConstraint("CK_Aziende_ArrotondamentoMinuti", "\"ArrotondamentoMinuti\" IN (5, 10, 15, 30)");
                    table.CheckConstraint("CK_Aziende_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
                });

            migrationBuilder.CreateTable(
                name: "Utenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FirebaseUid = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    NomeVisualizzato = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    GestorePiattaforma = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Utenti", x => x.Id);
                });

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
                    Decimali = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Sistema = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitaMisura", x => x.Id);
                    table.UniqueConstraint("AK_UnitaMisura_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_UnitaMisura_Decimali", "\"Decimali\" BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_UnitaMisura_Sistema", "NOT \"Sistema\" OR (\"Attivo\" AND \"Sigla\" = 'h')");
                    table.ForeignKey(
                        name: "FK_UnitaMisura_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Dipendenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    UtenteId = table.Column<int>(type: "integer", nullable: true),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Cognome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Ruolo = table.Column<short>(type: "smallint", nullable: false),
                    RegistraOre = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    OreGiornata = table.Column<decimal>(type: "numeric(4,2)", precision: 4, scale: 2, nullable: false, defaultValue: 8m),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dipendenti", x => x.Id);
                    table.UniqueConstraint("AK_Dipendenti_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Dipendenti_OreGiornata", "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
                    table.ForeignKey(
                        name: "FK_Dipendenti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dipendenti_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Dipendenti_Utenti_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CostiDipendenti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Dal = table.Column<DateOnly>(type: "date", nullable: false),
                    CostoOrario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostiDipendenti", x => x.Id);
                    table.CheckConstraint("CK_CostiDipendenti_CostoOrario", "\"CostoOrario\" > 0");
                    table.ForeignKey(
                        name: "FK_CostiDipendenti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiDipendenti_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiDipendenti_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CostiDipendenti_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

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

            migrationBuilder.CreateTable(
                name: "LoghiAzienda",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Contenuto = table.Column<byte[]>(type: "bytea", nullable: false),
                    TipoContenuto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Versione = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoghiAzienda", x => x.Id);
                    table.CheckConstraint("CK_LoghiAzienda_Dimensione", "octet_length(\"Contenuto\") BETWEEN 1 AND 524288");
                    table.CheckConstraint("CK_LoghiAzienda_Tipo", "\"TipoContenuto\" IN ('image/png', 'image/jpeg', 'image/webp')");
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CostiDipendenti_AziendaId_DipendenteId",
                table: "CostiDipendenti",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_CostiDipendenti_CreatoDaId",
                table: "CostiDipendenti",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CostiDipendenti_DipendenteId_Dal",
                table: "CostiDipendenti",
                columns: new[] { "DipendenteId", "Dal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostiDipendenti_ModificatoDaId",
                table: "CostiDipendenti",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_AziendaId_Email",
                table: "Dipendenti",
                columns: new[] { "AziendaId", "Email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_AziendaId_UtenteId",
                table: "Dipendenti",
                columns: new[] { "AziendaId", "UtenteId" },
                unique: true,
                filter: "\"UtenteId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_ModificatoDaId",
                table: "Dipendenti",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_UtenteId",
                table: "Dipendenti",
                column: "UtenteId");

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

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_AziendaId",
                table: "LoghiAzienda",
                column: "AziendaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_CreatoDaId",
                table: "LoghiAzienda",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_ModificatoDaId",
                table: "LoghiAzienda",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Utenti_FirebaseUid",
                table: "Utenti",
                column: "FirebaseUid",
                unique: true);

            // Ricerca senza accenti: unaccent() è solo STABLE, un involucro IMMUTABLE permette di indicizzarla.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION public.immutable_unaccent(text) RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent'::regdictionary, $1) $$;
                """);

            // Indici che EF non modella: sigla unica tra le attive (senza maiuscole) e una sola unità delle ore.
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_UnitaMisura_AziendaId_Sigla"
                    ON "UnitaMisura" ("AziendaId", lower("Sigla")) WHERE "Attivo";
                CREATE UNIQUE INDEX "UX_UnitaMisura_Sistema" ON "UnitaMisura" ("AziendaId") WHERE "Sistema";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS public.immutable_unaccent(text);");

            migrationBuilder.DropTable(
                name: "CostiDipendenti");

            migrationBuilder.DropTable(
                name: "InvitiDipendenti");

            migrationBuilder.DropTable(
                name: "LoghiAzienda");

            migrationBuilder.DropTable(
                name: "UnitaMisura");

            migrationBuilder.DropTable(
                name: "Dipendenti");

            migrationBuilder.DropTable(
                name: "Aziende");

            migrationBuilder.DropTable(
                name: "Utenti");
        }
    }
}
