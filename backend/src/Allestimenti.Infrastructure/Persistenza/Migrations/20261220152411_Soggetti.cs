using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Soggetti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Soggetti",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Forma = table.Column<short>(type: "smallint", nullable: false),
                    StatoCliente = table.Column<short>(type: "smallint", nullable: true),
                    Fornitore = table.Column<bool>(type: "boolean", nullable: false),
                    Denominazione = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Cognome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    NomeCompleto = table.Column<string>(type: "character varying(121)", maxLength: 121, nullable: false, computedColumnSql: "coalesce(\"Denominazione\", btrim(coalesce(\"Cognome\", '') || ' ' || coalesce(\"Nome\", '')))", stored: true),
                    PartitaIva = table.Column<string>(type: "character varying(28)", maxLength: 28, nullable: true),
                    IdPaese = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    CodiceFiscale = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CodiceSdi = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    Pec = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    TelefonoCifre = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, computedColumnSql: "right(regexp_replace(coalesce(\"Telefono\", ''), '[^0-9]', '', 'g'), 10)", stored: true),
                    Via = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Cap = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Comune = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Provincia = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    ConsegnaDiversa = table.Column<bool>(type: "boolean", nullable: false),
                    ConsegnaVia = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    ConsegnaCap = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    ConsegnaComune = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    ConsegnaProvincia = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    Origine = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    ProssimoContatto = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Soggetti", x => x.Id);
                    table.UniqueConstraint("AK_Soggetti_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Soggetti_Ruolo", "\"Fornitore\" OR \"StatoCliente\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_Soggetti_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Soggetti_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Soggetti_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArticoliFornitori",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    CodiceFornitore = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Prezzo = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    GiorniConsegna = table.Column<short>(type: "smallint", nullable: true),
                    Preferito = table.Column<bool>(type: "boolean", nullable: false),
                    AggiornatoIl = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticoliFornitori", x => x.Id);
                    table.CheckConstraint("CK_ArticoliFornitori_Valori", "\"Prezzo\" >= 0 AND (\"GiorniConsegna\" IS NULL OR \"GiorniConsegna\" >= 0)");
                    table.ForeignKey(
                        name: "FK_ArticoliFornitori_Articoli_AziendaId_ArticoloId",
                        columns: x => new { x.AziendaId, x.ArticoloId },
                        principalTable: "Articoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticoliFornitori_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArticoliFornitori_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArticoliFornitori_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArticoliFornitori_Soggetti_AziendaId_SoggettoId",
                        columns: x => new { x.AziendaId, x.SoggettoId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ContattiSoggetto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Ruolo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Principale = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContattiSoggetto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContattiSoggetto_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContattiSoggetto_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContattiSoggetto_Soggetti_SoggettoId",
                        column: x => x.SoggettoId,
                        principalTable: "Soggetti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "NoteSoggetto",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    Testo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NoteSoggetto", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NoteSoggetto_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NoteSoggetto_Soggetti_SoggettoId",
                        column: x => x.SoggettoId,
                        principalTable: "Soggetti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArticoliFornitori_ArticoloId_SoggettoId",
                table: "ArticoliFornitori",
                columns: new[] { "ArticoloId", "SoggettoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ArticoliFornitori_AziendaId_ArticoloId",
                table: "ArticoliFornitori",
                columns: new[] { "AziendaId", "ArticoloId" });

            migrationBuilder.CreateIndex(
                name: "IX_ArticoliFornitori_AziendaId_SoggettoId",
                table: "ArticoliFornitori",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ArticoliFornitori_CreatoDaId",
                table: "ArticoliFornitori",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticoliFornitori_ModificatoDaId",
                table: "ArticoliFornitori",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_ArticoliFornitori_Preferito",
                table: "ArticoliFornitori",
                column: "ArticoloId",
                unique: true,
                filter: "\"Preferito\"");

            migrationBuilder.CreateIndex(
                name: "IX_ContattiSoggetto_CreatoDaId",
                table: "ContattiSoggetto",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ContattiSoggetto_ModificatoDaId",
                table: "ContattiSoggetto",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ContattiSoggetto_SoggettoId",
                table: "ContattiSoggetto",
                column: "SoggettoId");

            migrationBuilder.CreateIndex(
                name: "UX_ContattiSoggetto_Principale",
                table: "ContattiSoggetto",
                column: "SoggettoId",
                unique: true,
                filter: "\"Principale\"");

            migrationBuilder.CreateIndex(
                name: "IX_NoteSoggetto_CreatoDaId",
                table: "NoteSoggetto",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_NoteSoggetto_SoggettoId_Data",
                table: "NoteSoggetto",
                columns: new[] { "SoggettoId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_CodiceFiscale",
                table: "Soggetti",
                columns: new[] { "AziendaId", "CodiceFiscale" },
                unique: true,
                filter: "\"CodiceFiscale\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_IdPaese_PartitaIva",
                table: "Soggetti",
                columns: new[] { "AziendaId", "IdPaese", "PartitaIva" },
                unique: true,
                filter: "\"PartitaIva\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_ProssimoContatto",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ProssimoContatto" },
                filter: "\"ProssimoContatto\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_CreatoDaId",
                table: "Soggetti",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_ModificatoDaId",
                table: "Soggetti",
                column: "ModificatoDaId");

            // Ricerca senza accenti (e nomi simili).
            migrationBuilder.Sql("""
                CREATE INDEX "IX_Soggetti_NomeCompleto_trgm" ON "Soggetti"
                    USING gin (immutable_unaccent("NomeCompleto") gin_trgm_ops);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArticoliFornitori");

            migrationBuilder.DropTable(
                name: "ContattiSoggetto");

            migrationBuilder.DropTable(
                name: "NoteSoggetto");

            migrationBuilder.DropTable(
                name: "Soggetti");
        }
    }
}
