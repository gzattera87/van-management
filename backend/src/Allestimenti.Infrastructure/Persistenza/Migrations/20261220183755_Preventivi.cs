using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Preventivi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Numeratori",
                columns: table => new
                {
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    TipoDocumento = table.Column<short>(type: "smallint", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Ultimo = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Numeratori", x => new { x.AziendaId, x.TipoDocumento, x.Anno });
                    table.ForeignKey(
                        name: "FK_Numeratori_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Preventivi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Revisione = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    Rapido = table.Column<bool>(type: "boolean", nullable: false),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    VeicoloId = table.Column<int>(type: "integer", nullable: true),
                    Oggetto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidoFino = table.Column<DateOnly>(type: "date", nullable: false),
                    ScontoPercento = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    CondizioniPagamento = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    NoteInterne = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Imponibile = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Totale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoTotale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoParziale = table.Column<bool>(type: "boolean", nullable: false),
                    InviatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    DecisoIl = table.Column<DateOnly>(type: "date", nullable: true),
                    MotivoRifiuto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChiavePdf = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Preventivi", x => x.Id);
                    table.CheckConstraint("CK_Preventivi_Sconto", "\"ScontoPercento\" BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_Preventivi_Stato", "\"Stato\" IN (1, 2, 3, 4, 5)");
                    table.ForeignKey(
                        name: "FK_Preventivi_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Preventivi_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Preventivi_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Preventivi_Soggetti_AziendaId_SoggettoId",
                        columns: x => new { x.AziendaId, x.SoggettoId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Preventivi_Veicoli_AziendaId_VeicoloId",
                        columns: x => new { x.AziendaId, x.VeicoloId },
                        principalTable: "Veicoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SezioniPreventivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PreventivoId = table.Column<int>(type: "integer", nullable: false),
                    Titolo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Facoltativa = table.Column<bool>(type: "boolean", nullable: false),
                    Selezionata = table.Column<bool>(type: "boolean", nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SezioniPreventivo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SezioniPreventivo_Preventivi_PreventivoId",
                        column: x => x.PreventivoId,
                        principalTable: "Preventivi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RighePreventivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SezioneId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: true),
                    DistintaBaseId = table.Column<int>(type: "integer", nullable: true),
                    TipoLavorazioneId = table.Column<int>(type: "integer", nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UnitaMisura = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrezzoUnitario = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CostoUnitario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    ScontoPercento = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    AliquotaIvaId = table.Column<int>(type: "integer", nullable: true),
                    PercentualeIva = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    NaturaIva = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    MostraComponenti = table.Column<bool>(type: "boolean", nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RighePreventivo", x => x.Id);
                    table.CheckConstraint("CK_RighePreventivo_Valori", "\"Quantita\" >= 0 AND \"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_RighePreventivo_AliquoteIva_AliquotaIvaId",
                        column: x => x.AliquotaIvaId,
                        principalTable: "AliquoteIva",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RighePreventivo_Articoli_ArticoloId",
                        column: x => x.ArticoloId,
                        principalTable: "Articoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RighePreventivo_DistinteBase_DistintaBaseId",
                        column: x => x.DistintaBaseId,
                        principalTable: "DistinteBase",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RighePreventivo_SezioniPreventivo_SezioneId",
                        column: x => x.SezioneId,
                        principalTable: "SezioniPreventivo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RighePreventivo_TipiLavorazione_TipoLavorazioneId",
                        column: x => x.TipoLavorazioneId,
                        principalTable: "TipiLavorazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_Anno_Numero_Revisione",
                table: "Preventivi",
                columns: new[] { "AziendaId", "Anno", "Numero", "Revisione" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_SoggettoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_Stato_ValidoFino",
                table: "Preventivi",
                columns: new[] { "AziendaId", "Stato", "ValidoFino" });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_VeicoloId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "VeicoloId" });

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_CreatoDaId",
                table: "Preventivi",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_ModificatoDaId",
                table: "Preventivi",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RighePreventivo_AliquotaIvaId",
                table: "RighePreventivo",
                column: "AliquotaIvaId");

            migrationBuilder.CreateIndex(
                name: "IX_RighePreventivo_ArticoloId",
                table: "RighePreventivo",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_RighePreventivo_DistintaBaseId",
                table: "RighePreventivo",
                column: "DistintaBaseId");

            migrationBuilder.CreateIndex(
                name: "IX_RighePreventivo_SezioneId",
                table: "RighePreventivo",
                column: "SezioneId");

            migrationBuilder.CreateIndex(
                name: "IX_RighePreventivo_TipoLavorazioneId",
                table: "RighePreventivo",
                column: "TipoLavorazioneId");

            migrationBuilder.CreateIndex(
                name: "IX_SezioniPreventivo_PreventivoId",
                table: "SezioniPreventivo",
                column: "PreventivoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Numeratori");

            migrationBuilder.DropTable(
                name: "RighePreventivo");

            migrationBuilder.DropTable(
                name: "SezioniPreventivo");

            migrationBuilder.DropTable(
                name: "Preventivi");
        }
    }
}
