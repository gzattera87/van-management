using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Anagrafiche : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CostoInternoOrario",
                table: "Dipendenti",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoOrario",
                table: "Dipendenti",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModificatoDaId",
                table: "Dipendenti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AliquotaIva",
                table: "Aziende",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 22.00m);

            migrationBuilder.AddColumn<short>(
                name: "ArrotondamentoMinuti",
                table: "Aziende",
                type: "smallint",
                nullable: false,
                defaultValue: (short)15);

            migrationBuilder.AddColumn<bool>(
                name: "ContaAndataRitorno",
                table: "Aziende",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostoKmPredefinito",
                table: "Aziende",
                type: "numeric(6,3)",
                precision: 6,
                scale: 3,
                nullable: false,
                defaultValue: 0.400m);

            migrationBuilder.CreateTable(
                name: "Attrezzature",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TipoCosto = table.Column<short>(type: "smallint", nullable: false),
                    Costo = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    UnitaMisura = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attrezzature", x => x.Id);
                    table.UniqueConstraint("AK_Attrezzature_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Attrezzature_Costo", "\"Costo\" >= 0");
                    table.CheckConstraint("CK_Attrezzature_UnitaOraria", "\"TipoCosto\" <> 1 OR \"UnitaMisura\" = 'h'");
                    table.ForeignKey(
                        name: "FK_Attrezzature_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Mezzi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Targa = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    CostoKm = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mezzi", x => x.Id);
                    table.UniqueConstraint("AK_Mezzi_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Mezzi_CostoKm", "\"CostoKm\" >= 0");
                    table.ForeignKey(
                        name: "FK_Mezzi_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipiAttivita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    TariffaOraria = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipiAttivita", x => x.Id);
                    table.UniqueConstraint("AK_TipiAttivita_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_TipiAttivita_TariffaOraria", "\"TariffaOraria\" >= 0");
                    table.ForeignKey(
                        name: "FK_TipiAttivita_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_ModificatoDaId",
                table: "Dipendenti",
                column: "ModificatoDaId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dipendenti_CostoInternoOrario",
                table: "Dipendenti",
                sql: "\"CostoInternoOrario\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dipendenti_CostoOrario",
                table: "Dipendenti",
                sql: "\"CostoOrario\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_AliquotaIva",
                table: "Aziende",
                sql: "\"AliquotaIva\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_ArrotondamentoMinuti",
                table: "Aziende",
                sql: "\"ArrotondamentoMinuti\" IN (5, 10, 15, 30)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_CostoKmPredefinito",
                table: "Aziende",
                sql: "\"CostoKmPredefinito\" >= 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Dipendenti_Dipendenti_ModificatoDaId",
                table: "Dipendenti",
                column: "ModificatoDaId",
                principalTable: "Dipendenti",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Nome unico (case-insensitive) tra gli elementi attivi dell'azienda: EF non modella indici su espressioni.
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "IX_TipiAttivita_AziendaId_Nome" ON "TipiAttivita" ("AziendaId", lower("Nome")) WHERE "Attivo";
                CREATE UNIQUE INDEX "IX_Attrezzature_AziendaId_Nome" ON "Attrezzature" ("AziendaId", lower("Nome")) WHERE "Attivo";
                """);

            // Dati iniziali per le aziende già esistenti (le nuove li ricevono da IDatiInizialiAzienda).
            migrationBuilder.Sql("""
                INSERT INTO "TipiAttivita" ("AziendaId", "Nome", "Ordine", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."Id", v.nome, (v.ord - 1)::smallint, true, now(), now()
                FROM "Aziende" a
                CROSS JOIN unnest(ARRAY['Tosatura prato', 'Potatura siepi', 'Potatura alberi', 'Pulizia aiuole',
                    'Raccolta foglie', 'Irrigazione', 'Semina e trapianti', 'Trattamenti', 'Sopralluogo',
                    'Progettazione']) WITH ORDINALITY AS v(nome, ord)
                WHERE NOT EXISTS (SELECT 1 FROM "TipiAttivita" t WHERE t."AziendaId" = a."Id");

                INSERT INTO "Attrezzature" ("AziendaId", "Nome", "TipoCosto", "Costo", "UnitaMisura", "Ordine", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."Id", v.nome, v.tipo, v.costo, v.unita, (v.ord - 1)::smallint, true, now(), now()
                FROM "Aziende" a
                CROSS JOIN (VALUES
                    (1, 'Tosaerba', 1::smallint, 4.00, 'h'),
                    (2, 'Trattorino rasaerba', 1::smallint, 10.00, 'h'),
                    (3, 'Decespugliatore', 1::smallint, 5.00, 'h'),
                    (4, 'Tagliasiepi', 1::smallint, 4.00, 'h'),
                    (5, 'Motosega', 1::smallint, 5.00, 'h'),
                    (6, 'Soffiatore', 1::smallint, 3.00, 'h'),
                    (7, 'Cippatrice', 1::smallint, 25.00, 'h'),
                    (8, 'Piattaforma aerea', 1::smallint, 30.00, 'h'),
                    (9, 'Conferimento verde', 2::smallint, 35.00, 'viaggio'),
                    (10, 'Terriccio', 2::smallint, 8.00, 'sacco')) AS v(ord, nome, tipo, costo, unita)
                WHERE NOT EXISTS (SELECT 1 FROM "Attrezzature" x WHERE x."AziendaId" = a."Id");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Dipendenti_Dipendenti_ModificatoDaId",
                table: "Dipendenti");

            migrationBuilder.DropTable(
                name: "Attrezzature");

            migrationBuilder.DropTable(
                name: "Mezzi");

            migrationBuilder.DropTable(
                name: "TipiAttivita");

            migrationBuilder.DropIndex(
                name: "IX_Dipendenti_ModificatoDaId",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dipendenti_CostoInternoOrario",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dipendenti_CostoOrario",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_AliquotaIva",
                table: "Aziende");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_ArrotondamentoMinuti",
                table: "Aziende");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_CostoKmPredefinito",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "CostoInternoOrario",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "CostoOrario",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "ModificatoDaId",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "AliquotaIva",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "ArrotondamentoMinuti",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "ContaAndataRitorno",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "CostoKmPredefinito",
                table: "Aziende");
        }
    }
}
