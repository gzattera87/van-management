using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Articoli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.CreateTable(
                name: "AliquoteIva",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Codice = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Percentuale = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Natura = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    RiferimentoNormativo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Predefinita = table.Column<bool>(type: "boolean", nullable: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AliquoteIva", x => x.Id);
                    table.UniqueConstraint("AK_AliquoteIva_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_AliquoteIva_Natura", "(\"Natura\" IS NOT NULL) = (\"Percentuale\" = 0)");
                    table.CheckConstraint("CK_AliquoteIva_Percentuale", "\"Percentuale\" BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_AliquoteIva_Predefinita", "NOT \"Predefinita\" OR \"Attivo\"");
                    table.ForeignKey(
                        name: "FK_AliquoteIva_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AliquoteIva_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AliquoteIva_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CategorieArticolo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CategoriaPadreId = table.Column<int>(type: "integer", nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategorieArticolo", x => x.Id);
                    table.UniqueConstraint("AK_CategorieArticolo_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.ForeignKey(
                        name: "FK_CategorieArticolo_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CategorieArticolo_CategorieArticolo_AziendaId_CategoriaPadr~",
                        columns: x => new { x.AziendaId, x.CategoriaPadreId },
                        principalTable: "CategorieArticolo",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CategorieArticolo_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CategorieArticolo_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipiLavorazione",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    TariffaOraria = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoOrarioStandard = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    AliquotaIvaId = table.Column<int>(type: "integer", nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipiLavorazione", x => x.Id);
                    table.UniqueConstraint("AK_TipiLavorazione_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_TipiLavorazione_Importi", "\"TariffaOraria\" >= 0 AND \"CostoOrarioStandard\" >= 0");
                    table.ForeignKey(
                        name: "FK_TipiLavorazione_AliquoteIva_AziendaId_AliquotaIvaId",
                        columns: x => new { x.AziendaId, x.AliquotaIvaId },
                        principalTable: "AliquoteIva",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TipiLavorazione_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TipiLavorazione_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TipiLavorazione_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Articoli",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Codice = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DescrizioneEstesa = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: true),
                    UnitaMisuraId = table.Column<int>(type: "integer", nullable: false),
                    PrezzoListino = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Costo = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    AliquotaIvaId = table.Column<int>(type: "integer", nullable: false),
                    PesoKg = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    CodiceBarre = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    GestitoAMagazzino = table.Column<bool>(type: "boolean", nullable: false),
                    ScortaMinima = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Articoli", x => x.Id);
                    table.UniqueConstraint("AK_Articoli_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Articoli_Importi", "\"PrezzoListino\" >= 0 AND (\"Costo\" IS NULL OR \"Costo\" >= 0)");
                    table.CheckConstraint("CK_Articoli_Magazzino", "NOT \"GestitoAMagazzino\" OR \"Tipo\" = 1");
                    table.ForeignKey(
                        name: "FK_Articoli_AliquoteIva_AziendaId_AliquotaIvaId",
                        columns: x => new { x.AziendaId, x.AliquotaIvaId },
                        principalTable: "AliquoteIva",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articoli_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articoli_CategorieArticolo_AziendaId_CategoriaId",
                        columns: x => new { x.AziendaId, x.CategoriaId },
                        principalTable: "CategorieArticolo",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articoli_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articoli_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articoli_UnitaMisura_AziendaId_UnitaMisuraId",
                        columns: x => new { x.AziendaId, x.UnitaMisuraId },
                        principalTable: "UnitaMisura",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AliquoteIva_CreatoDaId",
                table: "AliquoteIva",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_AliquoteIva_ModificatoDaId",
                table: "AliquoteIva",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_AliquoteIva_Predefinita",
                table: "AliquoteIva",
                column: "AziendaId",
                unique: true,
                filter: "\"Predefinita\"");

            migrationBuilder.CreateIndex(
                name: "IX_Articoli_AziendaId_AliquotaIvaId",
                table: "Articoli",
                columns: new[] { "AziendaId", "AliquotaIvaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Articoli_AziendaId_CategoriaId",
                table: "Articoli",
                columns: new[] { "AziendaId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Articoli_AziendaId_UnitaMisuraId",
                table: "Articoli",
                columns: new[] { "AziendaId", "UnitaMisuraId" });

            migrationBuilder.CreateIndex(
                name: "IX_Articoli_CreatoDaId",
                table: "Articoli",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Articoli_ModificatoDaId",
                table: "Articoli",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CategorieArticolo_AziendaId_CategoriaPadreId",
                table: "CategorieArticolo",
                columns: new[] { "AziendaId", "CategoriaPadreId" });

            migrationBuilder.CreateIndex(
                name: "IX_CategorieArticolo_CreatoDaId",
                table: "CategorieArticolo",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CategorieArticolo_ModificatoDaId",
                table: "CategorieArticolo",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_TipiLavorazione_AziendaId_AliquotaIvaId",
                table: "TipiLavorazione",
                columns: new[] { "AziendaId", "AliquotaIvaId" });

            migrationBuilder.CreateIndex(
                name: "IX_TipiLavorazione_CreatoDaId",
                table: "TipiLavorazione",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_TipiLavorazione_ModificatoDaId",
                table: "TipiLavorazione",
                column: "ModificatoDaId");

            // Unicità senza distinguere le maiuscole, che EF non esprime. Il codice articolo vale anche tra i disattivati.
            migrationBuilder.Sql("""
                CREATE UNIQUE INDEX "UX_Articoli_Codice" ON "Articoli" ("AziendaId", lower("Codice"));
                CREATE UNIQUE INDEX "UX_CategorieArticolo_Nome" ON "CategorieArticolo"
                    ("AziendaId", "CategoriaPadreId", lower("Nome")) NULLS NOT DISTINCT WHERE "Attivo";
                CREATE UNIQUE INDEX "UX_AliquoteIva_Codice" ON "AliquoteIva" ("AziendaId", lower("Codice")) WHERE "Attivo";
                CREATE UNIQUE INDEX "UX_TipiLavorazione_Nome" ON "TipiLavorazione" ("AziendaId", lower("Nome")) WHERE "Attivo";
                CREATE INDEX "IX_Articoli_Codice_trgm" ON "Articoli" USING gin (immutable_unaccent("Codice") gin_trgm_ops);
                CREATE INDEX "IX_Articoli_Descrizione_trgm" ON "Articoli"
                    USING gin (immutable_unaccent("Descrizione") gin_trgm_ops);
                """);

            // Aliquote e lavorazioni iniziali delle aziende già esistenti (le nuove le crea l'app).
            migrationBuilder.Sql("""
                INSERT INTO "AliquoteIva" ("AziendaId", "Codice", "Descrizione", "Percentuale", "Predefinita", "Attivo",
                    "CreatoIl", "ModificatoIl")
                SELECT a."Id", v.codice, v.descrizione, v.percentuale, v.predefinita, true, now(), now()
                FROM "Aziende" a CROSS JOIN (VALUES
                    ('22', 'IVA 22%', 22, true), ('10', 'IVA 10%', 10, false), ('4', 'IVA 4%', 4, false)
                ) AS v(codice, descrizione, percentuale, predefinita);

                INSERT INTO "TipiLavorazione" ("AziendaId", "Nome", "TariffaOraria", "CostoOrarioStandard",
                    "AliquotaIvaId", "Ordine", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."AziendaId", v.nome, 0, 0, a."Id", v.ordine, true, now(), now()
                FROM "AliquoteIva" a CROSS JOIN (VALUES
                    ('Progettazione', 0), ('Falegnameria', 1), ('Impianto elettrico', 2), ('Impianto idrico', 3),
                    ('Impianto gas', 4), ('Montaggio', 5), ('Manutenzione', 6)
                ) AS v(nome, ordine)
                WHERE a."Predefinita";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Articoli");

            migrationBuilder.DropTable(
                name: "TipiLavorazione");

            migrationBuilder.DropTable(
                name: "CategorieArticolo");

            migrationBuilder.DropTable(
                name: "AliquoteIva");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .OldAnnotation("Npgsql:PostgresExtension:unaccent", ",,");
        }
    }
}
