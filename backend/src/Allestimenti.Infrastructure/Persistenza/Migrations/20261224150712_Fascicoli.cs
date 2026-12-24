using System;
using Allestimenti.Domain;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Fascicoli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LunghezzaMm",
                table: "Veicoli",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PrimaImmatricolazione",
                table: "Veicoli",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModelliFascicolo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    ConfermatoIl = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelliFascicolo", x => x.Id);
                    table.UniqueConstraint("AK_ModelliFascicolo_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.ForeignKey(
                        name: "FK_ModelliFascicolo_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModelliFascicolo_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModelliFascicolo_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Fascicoli",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    ModelloId = table.Column<int>(type: "integer", nullable: false),
                    NomeModello = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    DataCollaudo = table.Column<DateOnly>(type: "date", nullable: true),
                    Esito = table.Column<short>(type: "smallint", nullable: true),
                    Protocollo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    RiservaKg = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fascicoli", x => x.Id);
                    table.CheckConstraint("CK_Fascicoli_Esito", "\"Esito\" IS NULL OR \"Esito\" IN (1, 2, 3)");
                    table.CheckConstraint("CK_Fascicoli_Riserva", "\"RiservaKg\" IS NULL OR \"RiservaKg\" >= 0");
                    table.ForeignKey(
                        name: "FK_Fascicoli_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fascicoli_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Fascicoli_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fascicoli_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fascicoli_ModelliFascicolo_AziendaId_ModelloId",
                        columns: x => new { x.AziendaId, x.ModelloId },
                        principalTable: "ModelliFascicolo",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "VociModello",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModelloId = table.Column<int>(type: "integer", nullable: false),
                    Titolo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Obbligatoria = table.Column<bool>(type: "boolean", nullable: false),
                    Riferimento = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VociModello", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VociModello_ModelliFascicolo_ModelloId",
                        column: x => x.ModelloId,
                        principalTable: "ModelliFascicolo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VociFascicolo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FascicoloId = table.Column<int>(type: "integer", nullable: false),
                    Titolo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Obbligatoria = table.Column<bool>(type: "boolean", nullable: false),
                    Riferimento = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    ResponsabileId = table.Column<int>(type: "integer", nullable: true),
                    EntroIl = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VociFascicolo", x => x.Id);
                    table.CheckConstraint("CK_VociFascicolo_Stato", "\"Stato\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_VociFascicolo_Dipendenti_ResponsabileId",
                        column: x => x.ResponsabileId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VociFascicolo_Fascicoli_FascicoloId",
                        column: x => x.FascicoloId,
                        principalTable: "Fascicoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AllegatiFascicolo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VoceId = table.Column<int>(type: "integer", nullable: false),
                    FotoId = table.Column<int>(type: "integer", nullable: true),
                    NomeFile = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ChiaveFile = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TipoContenuto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Byte = table.Column<int>(type: "integer", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AllegatiFascicolo", x => x.Id);
                    table.CheckConstraint("CK_AllegatiFascicolo_Byte", "\"Byte\" > 0");
                    table.ForeignKey(
                        name: "FK_AllegatiFascicolo_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AllegatiFascicolo_FotoCommesse_FotoId",
                        column: x => x.FotoId,
                        principalTable: "FotoCommesse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AllegatiFascicolo_VociFascicolo_VoceId",
                        column: x => x.VoceId,
                        principalTable: "VociFascicolo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AllegatiFascicolo_CreatoDaId",
                table: "AllegatiFascicolo",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_AllegatiFascicolo_FotoId",
                table: "AllegatiFascicolo",
                column: "FotoId");

            migrationBuilder.CreateIndex(
                name: "IX_AllegatiFascicolo_VoceId",
                table: "AllegatiFascicolo",
                column: "VoceId");

            migrationBuilder.CreateIndex(
                name: "IX_AllegatiFascicolo_VoceId_FotoId",
                table: "AllegatiFascicolo",
                columns: new[] { "VoceId", "FotoId" },
                unique: true,
                filter: "\"FotoId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Fascicoli_AziendaId_CommessaId",
                table: "Fascicoli",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fascicoli_AziendaId_ModelloId",
                table: "Fascicoli",
                columns: new[] { "AziendaId", "ModelloId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fascicoli_CommessaId",
                table: "Fascicoli",
                column: "CommessaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fascicoli_CreatoDaId",
                table: "Fascicoli",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Fascicoli_ModificatoDaId",
                table: "Fascicoli",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelliFascicolo_AziendaId_Nome",
                table: "ModelliFascicolo",
                columns: new[] { "AziendaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelliFascicolo_CreatoDaId",
                table: "ModelliFascicolo",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelliFascicolo_ModificatoDaId",
                table: "ModelliFascicolo",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_VociFascicolo_FascicoloId",
                table: "VociFascicolo",
                column: "FascicoloId");

            migrationBuilder.CreateIndex(
                name: "IX_VociFascicolo_ResponsabileId",
                table: "VociFascicolo",
                column: "ResponsabileId");

            migrationBuilder.CreateIndex(
                name: "IX_VociModello_ModelloId",
                table: "VociModello",
                column: "ModelloId");

            // Le aziende già presenti ricevono le bozze che le nuove hanno dalla creazione.
            foreach (var m in ModelliInizialiFascicolo.Tutti)
            {
                var voci = string.Join(", ", m.Voci.Select((v, i) =>
                    $"({Testo(v.Titolo)}, {Testo(v.Descrizione)}, {(v.Obbligatoria ? "true" : "false")}, {i})"));
                migrationBuilder.Sql($"""
                    WITH nuovi AS (
                        INSERT INTO "ModelliFascicolo" ("AziendaId", "Nome", "Descrizione", "Attivo", "CreatoIl", "ModificatoIl")
                        SELECT "Id", {Testo(m.Nome)}, {Testo(m.Descrizione)}, true, now(), now() FROM "Aziende"
                        RETURNING "Id")
                    INSERT INTO "VociModello" ("ModelloId", "Titolo", "Descrizione", "Obbligatoria", "Ordine", "CreatoIl", "ModificatoIl")
                    SELECT nuovi."Id", v.titolo, v.descrizione, v.obbligatoria, v.ordine, now(), now()
                    FROM nuovi CROSS JOIN (VALUES {voci}) AS v(titolo, descrizione, obbligatoria, ordine);
                    """);
            }
        }

        private static string Testo(string? s) => s is null ? "NULL::varchar" : $"'{s.Replace("'", "''")}'";

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AllegatiFascicolo");

            migrationBuilder.DropTable(
                name: "VociModello");

            migrationBuilder.DropTable(
                name: "VociFascicolo");

            migrationBuilder.DropTable(
                name: "Fascicoli");

            migrationBuilder.DropTable(
                name: "ModelliFascicolo");

            migrationBuilder.DropColumn(
                name: "LunghezzaMm",
                table: "Veicoli");

            migrationBuilder.DropColumn(
                name: "PrimaImmatricolazione",
                table: "Veicoli");
        }
    }
}
