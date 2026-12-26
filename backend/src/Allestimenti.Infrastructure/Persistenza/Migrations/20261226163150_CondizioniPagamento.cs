using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class CondizioniPagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CondizioneAcquistoId",
                table: "Soggetti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CondizioneVenditaId",
                table: "Soggetti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModalitaAcquistoId",
                table: "Soggetti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModalitaVenditaId",
                table: "Soggetti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CondizioneDescrizione",
                table: "Preventivi",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CondizionePagamentoId",
                table: "Preventivi",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModalitaNome",
                table: "Preventivi",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModalitaPagamentoId",
                table: "Preventivi",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CondizioneDescrizione",
                table: "Fatture",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CondizionePagamentoId",
                table: "Fatture",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModalitaNome",
                table: "Fatture",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModalitaPagamentoId",
                table: "Fatture",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CondizioniPagamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Predefinita = table.Column<bool>(type: "boolean", nullable: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CondizioniPagamento", x => x.Id);
                    table.UniqueConstraint("AK_CondizioniPagamento_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_CondizioniPagamento_Predefinita", "NOT \"Predefinita\" OR \"Attivo\"");
                    table.ForeignKey(
                        name: "FK_CondizioniPagamento_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CondizioniPagamento_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CondizioniPagamento_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ModalitaPagamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Codice = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    Predefinita = table.Column<bool>(type: "boolean", nullable: false),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModalitaPagamento", x => x.Id);
                    table.UniqueConstraint("AK_ModalitaPagamento_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_ModalitaPagamento_Codice", "\"Codice\" ~ '^MP(0[1-9]|1[0-9]|2[0-3])$'");
                    table.CheckConstraint("CK_ModalitaPagamento_Predefinita", "NOT \"Predefinita\" OR \"Attivo\"");
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ModalitaPagamento_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RateCondizione",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CondizioneId = table.Column<int>(type: "integer", nullable: false),
                    Percentuale = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Giorni = table.Column<short>(type: "smallint", nullable: false),
                    FineMese = table.Column<bool>(type: "boolean", nullable: false),
                    GiorniDopo = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    Ordine = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RateCondizione", x => x.Id);
                    table.CheckConstraint("CK_RateCondizione_Giorni", "\"Giorni\" BETWEEN 0 AND 365");
                    table.CheckConstraint("CK_RateCondizione_GiorniDopo", "\"GiorniDopo\" BETWEEN 0 AND 31 AND (\"GiorniDopo\" = 0 OR \"FineMese\")");
                    table.CheckConstraint("CK_RateCondizione_Percentuale", "\"Percentuale\" > 0 AND \"Percentuale\" <= 100");
                    table.ForeignKey(
                        name: "FK_RateCondizione_CondizioniPagamento_CondizioneId",
                        column: x => x.CondizioneId,
                        principalTable: "CondizioniPagamento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_CondizioneAcquistoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "CondizioneAcquistoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_CondizioneVenditaId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "CondizioneVenditaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_ModalitaAcquistoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ModalitaAcquistoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_ModalitaVenditaId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ModalitaVenditaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_CondizionePagamentoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "CondizionePagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_ModalitaPagamentoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "ModalitaPagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_CondizionePagamentoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "CondizionePagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_ModalitaPagamentoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "ModalitaPagamentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_CondizioniPagamento_AziendaId_Nome",
                table: "CondizioniPagamento",
                columns: new[] { "AziendaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CondizioniPagamento_CreatoDaId",
                table: "CondizioniPagamento",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_CondizioniPagamento_ModificatoDaId",
                table: "CondizioniPagamento",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_CondizioniPagamento_Predefinita",
                table: "CondizioniPagamento",
                column: "AziendaId",
                unique: true,
                filter: "\"Predefinita\"");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_AziendaId_Nome",
                table: "ModalitaPagamento",
                columns: new[] { "AziendaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_CreatoDaId",
                table: "ModalitaPagamento",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ModalitaPagamento_ModificatoDaId",
                table: "ModalitaPagamento",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "UX_ModalitaPagamento_Predefinita",
                table: "ModalitaPagamento",
                column: "AziendaId",
                unique: true,
                filter: "\"Predefinita\"");

            migrationBuilder.CreateIndex(
                name: "IX_RateCondizione_CondizioneId",
                table: "RateCondizione",
                column: "CondizioneId");

            migrationBuilder.AddForeignKey(
                name: "FK_Fatture_CondizioniPagamento_AziendaId_CondizionePagamentoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "CondizionePagamentoId" },
                principalTable: "CondizioniPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Fatture_ModalitaPagamento_AziendaId_ModalitaPagamentoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "ModalitaPagamentoId" },
                principalTable: "ModalitaPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Preventivi_CondizioniPagamento_AziendaId_CondizionePagament~",
                table: "Preventivi",
                columns: new[] { "AziendaId", "CondizionePagamentoId" },
                principalTable: "CondizioniPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Preventivi_ModalitaPagamento_AziendaId_ModalitaPagamentoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "ModalitaPagamentoId" },
                principalTable: "ModalitaPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Soggetti_CondizioniPagamento_AziendaId_CondizioneAcquistoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "CondizioneAcquistoId" },
                principalTable: "CondizioniPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Soggetti_CondizioniPagamento_AziendaId_CondizioneVenditaId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "CondizioneVenditaId" },
                principalTable: "CondizioniPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Soggetti_ModalitaPagamento_AziendaId_ModalitaAcquistoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ModalitaAcquistoId" },
                principalTable: "ModalitaPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Soggetti_ModalitaPagamento_AziendaId_ModalitaVenditaId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ModalitaVenditaId" },
                principalTable: "ModalitaPagamento",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            // --- Dati: condizioni e modalità di ogni azienda esistente, con la conversione dei giorni di pagamento ---
            migrationBuilder.Sql("""
                INSERT INTO "CondizioniPagamento" ("AziendaId", "Nome", "Predefinita", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."Id", c.nome, c.giorni IS NOT NULL AND c.giorni = a."GiorniPagamento", TRUE, now(), now()
                FROM "Aziende" a
                CROSS JOIN (VALUES ('Rimessa diretta', 0), ('30 giorni', 30), ('60 giorni', 60), ('30 giorni fine mese', NULL),
                    ('60 giorni fine mese', NULL), ('30/60 fine mese', NULL), ('30/60/90 fine mese', NULL)) AS c(nome, giorni);

                INSERT INTO "RateCondizione" ("CondizioneId", "Percentuale", "Giorni", "FineMese", "GiorniDopo", "Ordine")
                SELECT c."Id", r.percentuale, r.giorni, r.fine_mese, 0, r.ordine
                FROM "CondizioniPagamento" c
                JOIN (VALUES ('Rimessa diretta', 100, 0, FALSE, 0), ('30 giorni', 100, 30, FALSE, 0), ('60 giorni', 100, 60, FALSE, 0),
                    ('30 giorni fine mese', 100, 30, TRUE, 0), ('60 giorni fine mese', 100, 60, TRUE, 0),
                    ('30/60 fine mese', 50, 30, TRUE, 0), ('30/60 fine mese', 50, 60, TRUE, 1),
                    ('30/60/90 fine mese', 33.33, 30, TRUE, 0), ('30/60/90 fine mese', 33.33, 60, TRUE, 1),
                    ('30/60/90 fine mese', 33.34, 90, TRUE, 2)) AS r(nome, percentuale, giorni, fine_mese, ordine)
                    ON r.nome = c."Nome";

                INSERT INTO "CondizioniPagamento" ("AziendaId", "Nome", "Predefinita", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."Id", a."GiorniPagamento" || ' giorni', TRUE, TRUE, now(), now()
                FROM "Aziende" a WHERE a."GiorniPagamento" NOT IN (0, 30, 60);

                INSERT INTO "RateCondizione" ("CondizioneId", "Percentuale", "Giorni", "FineMese", "GiorniDopo", "Ordine")
                SELECT c."Id", 100, a."GiorniPagamento", FALSE, 0, 0
                FROM "CondizioniPagamento" c JOIN "Aziende" a ON a."Id" = c."AziendaId"
                WHERE a."GiorniPagamento" NOT IN (0, 30, 60) AND c."Predefinita";

                INSERT INTO "ModalitaPagamento" ("AziendaId", "Nome", "Codice", "Predefinita", "Attivo", "CreatoIl", "ModificatoIl")
                SELECT a."Id", m.nome, m.codice, m.predefinita, TRUE, now(), now()
                FROM "Aziende" a
                CROSS JOIN (VALUES ('Bonifico', 'MP05', TRUE), ('Contanti', 'MP01', FALSE), ('Carta di pagamento', 'MP08', FALSE),
                    ('Ri.Ba.', 'MP12', FALSE), ('Assegno', 'MP02', FALSE)) AS m(nome, codice, predefinita);

                UPDATE "Fatture" f SET "ModalitaPagamentoId" = m."Id", "ModalitaNome" = m."Nome"
                FROM "ModalitaPagamento" m
                WHERE m."AziendaId" = f."AziendaId" AND m."Codice" = f."ModalitaPagamento";

                -- Solo le bozze (non le note di credito): i documenti emessi restano com'erano.
                UPDATE "Fatture" f SET "CondizionePagamentoId" = c."Id", "CondizioneDescrizione" = c."Nome"
                FROM "CondizioniPagamento" c
                WHERE c."AziendaId" = f."AziendaId" AND c."Predefinita" AND f."Stato" = 1 AND f."Tipo" <> 3;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_GiorniPagamento",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "GiorniPagamento",
                table: "Aziende");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "GiorniPagamento",
                table: "Aziende",
                type: "smallint",
                nullable: false,
                defaultValue: (short)30);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_GiorniPagamento",
                table: "Aziende",
                sql: "\"GiorniPagamento\" BETWEEN 0 AND 365");

            migrationBuilder.Sql("""
                UPDATE "Aziende" a SET "GiorniPagamento" = r."Giorni"
                FROM "CondizioniPagamento" c
                JOIN "RateCondizione" r ON r."CondizioneId" = c."Id" AND r."Ordine" = 0
                WHERE c."AziendaId" = a."Id" AND c."Predefinita";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Fatture_CondizioniPagamento_AziendaId_CondizionePagamentoId",
                table: "Fatture");

            migrationBuilder.DropForeignKey(
                name: "FK_Fatture_ModalitaPagamento_AziendaId_ModalitaPagamentoId",
                table: "Fatture");

            migrationBuilder.DropForeignKey(
                name: "FK_Preventivi_CondizioniPagamento_AziendaId_CondizionePagament~",
                table: "Preventivi");

            migrationBuilder.DropForeignKey(
                name: "FK_Preventivi_ModalitaPagamento_AziendaId_ModalitaPagamentoId",
                table: "Preventivi");

            migrationBuilder.DropForeignKey(
                name: "FK_Soggetti_CondizioniPagamento_AziendaId_CondizioneAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropForeignKey(
                name: "FK_Soggetti_CondizioniPagamento_AziendaId_CondizioneVenditaId",
                table: "Soggetti");

            migrationBuilder.DropForeignKey(
                name: "FK_Soggetti_ModalitaPagamento_AziendaId_ModalitaAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropForeignKey(
                name: "FK_Soggetti_ModalitaPagamento_AziendaId_ModalitaVenditaId",
                table: "Soggetti");

            migrationBuilder.DropTable(
                name: "ModalitaPagamento");

            migrationBuilder.DropTable(
                name: "RateCondizione");

            migrationBuilder.DropTable(
                name: "CondizioniPagamento");

            migrationBuilder.DropIndex(
                name: "IX_Soggetti_AziendaId_CondizioneAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropIndex(
                name: "IX_Soggetti_AziendaId_CondizioneVenditaId",
                table: "Soggetti");

            migrationBuilder.DropIndex(
                name: "IX_Soggetti_AziendaId_ModalitaAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropIndex(
                name: "IX_Soggetti_AziendaId_ModalitaVenditaId",
                table: "Soggetti");

            migrationBuilder.DropIndex(
                name: "IX_Preventivi_AziendaId_CondizionePagamentoId",
                table: "Preventivi");

            migrationBuilder.DropIndex(
                name: "IX_Preventivi_AziendaId_ModalitaPagamentoId",
                table: "Preventivi");

            migrationBuilder.DropIndex(
                name: "IX_Fatture_AziendaId_CondizionePagamentoId",
                table: "Fatture");

            migrationBuilder.DropIndex(
                name: "IX_Fatture_AziendaId_ModalitaPagamentoId",
                table: "Fatture");

            migrationBuilder.DropColumn(
                name: "CondizioneAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropColumn(
                name: "CondizioneVenditaId",
                table: "Soggetti");

            migrationBuilder.DropColumn(
                name: "ModalitaAcquistoId",
                table: "Soggetti");

            migrationBuilder.DropColumn(
                name: "ModalitaVenditaId",
                table: "Soggetti");

            migrationBuilder.DropColumn(
                name: "CondizioneDescrizione",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "CondizionePagamentoId",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "ModalitaNome",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "ModalitaPagamentoId",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "CondizioneDescrizione",
                table: "Fatture");

            migrationBuilder.DropColumn(
                name: "CondizionePagamentoId",
                table: "Fatture");

            migrationBuilder.DropColumn(
                name: "ModalitaNome",
                table: "Fatture");

            migrationBuilder.DropColumn(
                name: "ModalitaPagamentoId",
                table: "Fatture");
        }
    }
}
