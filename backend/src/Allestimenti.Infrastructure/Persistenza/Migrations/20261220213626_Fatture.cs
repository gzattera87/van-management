using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Fatture : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CapitaleSociale",
                table: "Aziende",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "GiorniPagamento",
                table: "Aziende",
                type: "smallint",
                nullable: false,
                defaultValue: (short)30);

            migrationBuilder.AddColumn<bool>(
                name: "InLiquidazione",
                table: "Aziende",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PrefissoFattura",
                table: "Aziende",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReaNumero",
                table: "Aziende",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReaUfficio",
                table: "Aziende",
                type: "character varying(2)",
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RegimeFiscale",
                table: "Aziende",
                type: "character varying(4)",
                maxLength: 4,
                nullable: false,
                defaultValue: "RF01");

            migrationBuilder.AddColumn<bool>(
                name: "SocioUnico",
                table: "Aziende",
                type: "boolean",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Fatture",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: true),
                    NumeroStampato = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: true),
                    FatturaOrigineId = table.Column<int>(type: "integer", nullable: true),
                    DatiCliente = table.Column<string>(type: "jsonb", nullable: true),
                    Causale = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ModalitaPagamento = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    BolloVirtuale = table.Column<bool>(type: "boolean", nullable: false),
                    Imponibile = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Totale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    NomeFile = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ChiaveXml = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ChiavePdf = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EmessaIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CaricataIl = table.Column<DateOnly>(type: "date", nullable: true),
                    MotivoScarto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fatture", x => x.Id);
                    table.UniqueConstraint("AK_Fatture_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Fatture_Importi", "\"Imponibile\" >= 0 AND \"Iva\" >= 0 AND \"Totale\" >= 0");
                    table.CheckConstraint("CK_Fatture_NotaCredito", "\"Tipo\" <> 3 OR \"FatturaOrigineId\" IS NOT NULL");
                    table.CheckConstraint("CK_Fatture_Numero", "\"Stato\" NOT IN (2, 3) OR \"Numero\" IS NOT NULL");
                    table.CheckConstraint("CK_Fatture_Stato", "\"Stato\" IN (1, 2, 3, 4)");
                    table.CheckConstraint("CK_Fatture_Tipo", "\"Tipo\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_Fatture_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fatture_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fatture_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fatture_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fatture_Fatture_AziendaId_FatturaOrigineId",
                        columns: x => new { x.AziendaId, x.FatturaOrigineId },
                        principalTable: "Fatture",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fatture_Soggetti_AziendaId_SoggettoId",
                        columns: x => new { x.AziendaId, x.SoggettoId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RigheFattura",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FatturaId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    UnitaMisura = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrezzoUnitario = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ScontoPercento = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    AliquotaIvaId = table.Column<int>(type: "integer", nullable: true),
                    PercentualeIva = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    NaturaIva = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    RiferimentoNormativo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    FatturaAccontoId = table.Column<int>(type: "integer", nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RigheFattura", x => x.Id);
                    table.CheckConstraint("CK_RigheFattura_Natura", "\"Tipo\" = 4 OR (\"PercentualeIva\" = 0) = (\"NaturaIva\" IS NOT NULL)");
                    table.CheckConstraint("CK_RigheFattura_Tipo", "\"Tipo\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_RigheFattura_AliquoteIva_AliquotaIvaId",
                        column: x => x.AliquotaIvaId,
                        principalTable: "AliquoteIva",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheFattura_Fatture_FatturaAccontoId",
                        column: x => x.FatturaAccontoId,
                        principalTable: "Fatture",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheFattura_Fatture_FatturaId",
                        column: x => x.FatturaId,
                        principalTable: "Fatture",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Scadenze",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Verso = table.Column<short>(type: "smallint", nullable: false),
                    FatturaId = table.Column<int>(type: "integer", nullable: true),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Scadenze", x => x.Id);
                    table.CheckConstraint("CK_Scadenze_Verso", "\"Verso\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_Scadenze_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Scadenze_Fatture_AziendaId_FatturaId",
                        columns: x => new { x.AziendaId, x.FatturaId },
                        principalTable: "Fatture",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Scadenze_Soggetti_AziendaId_SoggettoId",
                        columns: x => new { x.AziendaId, x.SoggettoId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_GiorniPagamento",
                table: "Aziende",
                sql: "\"GiorniPagamento\" BETWEEN 0 AND 365");

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_Anno_Numero",
                table: "Fatture",
                columns: new[] { "AziendaId", "Anno", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_CommessaId",
                table: "Fatture",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_FatturaOrigineId",
                table: "Fatture",
                columns: new[] { "AziendaId", "FatturaOrigineId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_NomeFile",
                table: "Fatture",
                columns: new[] { "AziendaId", "NomeFile" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_SoggettoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_Stato_Data",
                table: "Fatture",
                columns: new[] { "AziendaId", "Stato", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_CommessaId",
                table: "Fatture",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_CreatoDaId",
                table: "Fatture",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_ModificatoDaId",
                table: "Fatture",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheFattura_AliquotaIvaId",
                table: "RigheFattura",
                column: "AliquotaIvaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheFattura_FatturaAccontoId",
                table: "RigheFattura",
                column: "FatturaAccontoId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheFattura_FatturaId",
                table: "RigheFattura",
                column: "FatturaId");

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_AziendaId_FatturaId",
                table: "Scadenze",
                columns: new[] { "AziendaId", "FatturaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_AziendaId_SoggettoId",
                table: "Scadenze",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_AziendaId_Verso_Data",
                table: "Scadenze",
                columns: new[] { "AziendaId", "Verso", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Scadenze_FatturaId",
                table: "Scadenze",
                column: "FatturaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RigheFattura");

            migrationBuilder.DropTable(
                name: "Scadenze");

            migrationBuilder.DropTable(
                name: "Fatture");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_GiorniPagamento",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "CapitaleSociale",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "GiorniPagamento",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "InLiquidazione",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "PrefissoFattura",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "ReaNumero",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "ReaUfficio",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "RegimeFiscale",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "SocioUnico",
                table: "Aziende");
        }
    }
}
