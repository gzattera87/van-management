using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Commesse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_RighePreventivo_Valori",
                table: "RighePreventivo");

            migrationBuilder.AddColumn<int>(
                name: "CommessaId",
                table: "Preventivi",
                type: "integer",
                nullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Preventivi_AziendaId_Id",
                table: "Preventivi",
                columns: new[] { "AziendaId", "Id" });

            migrationBuilder.CreateTable(
                name: "Commesse",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    VeicoloId = table.Column<int>(type: "integer", nullable: true),
                    PreventivoId = table.Column<int>(type: "integer", nullable: true),
                    Titolo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ArrivoPrevisto = table.Column<DateOnly>(type: "date", nullable: true),
                    ConsegnaPrevista = table.Column<DateOnly>(type: "date", nullable: true),
                    ArrivatoIl = table.Column<DateOnly>(type: "date", nullable: true),
                    ConsegnatoIl = table.Column<DateOnly>(type: "date", nullable: true),
                    KmArrivo = table.Column<int>(type: "integer", nullable: true),
                    NoteInterne = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    NoteOfficina = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    MotivoAnnullo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CostoPreventivato = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    RicavoPrevisto = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ChiaveConferma = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Commesse", x => x.Id);
                    table.UniqueConstraint("AK_Commesse_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Commesse_Allestimento", "\"Tipo\" <> 1 OR \"PreventivoId\" IS NOT NULL");
                    table.CheckConstraint("CK_Commesse_Stato", "\"Stato\" IN (1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("CK_Commesse_Tipo", "\"Tipo\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_Commesse_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Commesse_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Commesse_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Commesse_Preventivi_AziendaId_PreventivoId",
                        columns: x => new { x.AziendaId, x.PreventivoId },
                        principalTable: "Preventivi",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Commesse_Soggetti_AziendaId_SoggettoId",
                        columns: x => new { x.AziendaId, x.SoggettoId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Commesse_Veicoli_AziendaId_VeicoloId",
                        columns: x => new { x.AziendaId, x.VeicoloId },
                        principalTable: "Veicoli",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FasiCommessa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    TipoLavorazioneId = table.Column<int>(type: "integer", nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    MinutiPrevisti = table.Column<int>(type: "integer", nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    FattaIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    FattaDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FasiCommessa", x => x.Id);
                    table.CheckConstraint("CK_FasiCommessa_Minuti", "\"MinutiPrevisti\" >= 0");
                    table.CheckConstraint("CK_FasiCommessa_Stato", "\"Stato\" IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_FasiCommessa_Commesse_CommessaId",
                        column: x => x.CommessaId,
                        principalTable: "Commesse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FasiCommessa_Dipendenti_FattaDaId",
                        column: x => x.FattaDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FasiCommessa_TipiLavorazione_TipoLavorazioneId",
                        column: x => x.TipoLavorazioneId,
                        principalTable: "TipiLavorazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RateCommessa",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Percentuale = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Evento = table.Column<short>(type: "smallint", nullable: false),
                    DataPrevista = table.Column<DateOnly>(type: "date", nullable: true),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RateCommessa", x => x.Id);
                    table.CheckConstraint("CK_RateCommessa_Evento", "\"Evento\" IN (1, 2, 3)");
                    table.CheckConstraint("CK_RateCommessa_Valori", "\"Importo\" >= 0 AND (\"Percentuale\" IS NULL OR \"Percentuale\" BETWEEN 0 AND 100)");
                    table.ForeignKey(
                        name: "FK_RateCommessa_Commesse_CommessaId",
                        column: x => x.CommessaId,
                        principalTable: "Commesse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VociBudget",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    PreventivoId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<short>(type: "smallint", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: true),
                    TipoLavorazioneId = table.Column<int>(type: "integer", nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    UnitaMisura = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    Quantita = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    CostoUnitario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: true),
                    Costo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VociBudget", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VociBudget_Articoli_ArticoloId",
                        column: x => x.ArticoloId,
                        principalTable: "Articoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VociBudget_Commesse_CommessaId",
                        column: x => x.CommessaId,
                        principalTable: "Commesse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VociBudget_Preventivi_PreventivoId",
                        column: x => x.PreventivoId,
                        principalTable: "Preventivi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VociBudget_TipiLavorazione_TipoLavorazioneId",
                        column: x => x.TipoLavorazioneId,
                        principalTable: "TipiLavorazione",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FotoCommesse",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    CommessaId = table.Column<int>(type: "integer", nullable: false),
                    FaseId = table.Column<int>(type: "integer", nullable: true),
                    Momento = table.Column<short>(type: "smallint", nullable: false),
                    Didascalia = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ChiaveFile = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ChiaveMiniatura = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Byte = table.Column<int>(type: "integer", nullable: false),
                    ScattataIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FotoCommesse", x => x.Id);
                    table.CheckConstraint("CK_FotoCommesse_Byte", "\"Byte\" > 0");
                    table.CheckConstraint("CK_FotoCommesse_Momento", "\"Momento\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_FotoCommesse_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FotoCommesse_Commesse_AziendaId_CommessaId",
                        columns: x => new { x.AziendaId, x.CommessaId },
                        principalTable: "Commesse",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FotoCommesse_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FotoCommesse_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_FotoCommesse_FasiCommessa_FaseId",
                        column: x => x.FaseId,
                        principalTable: "FasiCommessa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_RighePreventivo_Valori",
                table: "RighePreventivo",
                sql: "\"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100");

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_CommessaId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_AziendaId_Anno_Numero",
                table: "Commesse",
                columns: new[] { "AziendaId", "Anno", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_AziendaId_SoggettoId",
                table: "Commesse",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_AziendaId_Stato",
                table: "Commesse",
                columns: new[] { "AziendaId", "Stato" });

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_AziendaId_VeicoloId",
                table: "Commesse",
                columns: new[] { "AziendaId", "VeicoloId" });

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_CreatoDaId",
                table: "Commesse",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_ModificatoDaId",
                table: "Commesse",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_SoggettoId",
                table: "Commesse",
                column: "SoggettoId");

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_VeicoloId",
                table: "Commesse",
                column: "VeicoloId");

            migrationBuilder.CreateIndex(
                name: "UX_Commesse_Preventivo",
                table: "Commesse",
                columns: new[] { "AziendaId", "PreventivoId" },
                unique: true,
                filter: "\"PreventivoId\" IS NOT NULL AND \"Stato\" <> 6");

            migrationBuilder.CreateIndex(
                name: "IX_FasiCommessa_CommessaId",
                table: "FasiCommessa",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_FasiCommessa_FattaDaId",
                table: "FasiCommessa",
                column: "FattaDaId");

            migrationBuilder.CreateIndex(
                name: "IX_FasiCommessa_TipoLavorazioneId",
                table: "FasiCommessa",
                column: "TipoLavorazioneId");

            migrationBuilder.CreateIndex(
                name: "IX_FotoCommesse_AziendaId_CommessaId",
                table: "FotoCommesse",
                columns: new[] { "AziendaId", "CommessaId" });

            migrationBuilder.CreateIndex(
                name: "IX_FotoCommesse_CommessaId",
                table: "FotoCommesse",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_FotoCommesse_CreatoDaId",
                table: "FotoCommesse",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_FotoCommesse_FaseId",
                table: "FotoCommesse",
                column: "FaseId");

            migrationBuilder.CreateIndex(
                name: "IX_FotoCommesse_ModificatoDaId",
                table: "FotoCommesse",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RateCommessa_CommessaId",
                table: "RateCommessa",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_VociBudget_ArticoloId",
                table: "VociBudget",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_VociBudget_CommessaId",
                table: "VociBudget",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_VociBudget_PreventivoId",
                table: "VociBudget",
                column: "PreventivoId");

            migrationBuilder.CreateIndex(
                name: "IX_VociBudget_TipoLavorazioneId",
                table: "VociBudget",
                column: "TipoLavorazioneId");

            migrationBuilder.AddForeignKey(
                name: "FK_Preventivi_Commesse_AziendaId_CommessaId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "CommessaId" },
                principalTable: "Commesse",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Preventivi_Commesse_AziendaId_CommessaId",
                table: "Preventivi");

            migrationBuilder.DropTable(
                name: "FotoCommesse");

            migrationBuilder.DropTable(
                name: "RateCommessa");

            migrationBuilder.DropTable(
                name: "VociBudget");

            migrationBuilder.DropTable(
                name: "FasiCommessa");

            migrationBuilder.DropTable(
                name: "Commesse");

            migrationBuilder.DropCheckConstraint(
                name: "CK_RighePreventivo_Valori",
                table: "RighePreventivo");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Preventivi_AziendaId_Id",
                table: "Preventivi");

            migrationBuilder.DropIndex(
                name: "IX_Preventivi_AziendaId_CommessaId",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "CommessaId",
                table: "Preventivi");

            migrationBuilder.AddCheckConstraint(
                name: "CK_RighePreventivo_Valori",
                table: "RighePreventivo",
                sql: "\"Quantita\" >= 0 AND \"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100");
        }
    }
}
