using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Acquisti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrdiniFornitore",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Anno = table.Column<short>(type: "smallint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    FornitoreId = table.Column<int>(type: "integer", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    ConsegnaPrevista = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Totale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ChiavePdf = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    InviatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdiniFornitore", x => x.Id);
                    table.UniqueConstraint("AK_OrdiniFornitore_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_OrdiniFornitore_Stato", "\"Stato\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_OrdiniFornitore_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdiniFornitore_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdiniFornitore_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrdiniFornitore_Soggetti_AziendaId_FornitoreId",
                        columns: x => new { x.AziendaId, x.FornitoreId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArriviMerce",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    OrdineId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    RiferimentoDdt = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Annullato = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArriviMerce", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArriviMerce_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArriviMerce_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArriviMerce_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ArriviMerce_OrdiniFornitore_AziendaId_OrdineId",
                        columns: x => new { x.AziendaId, x.OrdineId },
                        principalTable: "OrdiniFornitore",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RigheOrdineFornitore",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrdineId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: true),
                    CommessaId = table.Column<int>(type: "integer", nullable: true),
                    CodiceFornitore = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    UnitaMisura = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    PrezzoUnitario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    ScontoPercento = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RigheOrdineFornitore", x => x.Id);
                    table.CheckConstraint("CK_RigheOrdineFornitore_Valori", "\"Quantita\" > 0 AND \"PrezzoUnitario\" >= 0 AND \"ScontoPercento\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_RigheOrdineFornitore_Articoli_ArticoloId",
                        column: x => x.ArticoloId,
                        principalTable: "Articoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheOrdineFornitore_Commesse_CommessaId",
                        column: x => x.CommessaId,
                        principalTable: "Commesse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheOrdineFornitore_OrdiniFornitore_OrdineId",
                        column: x => x.OrdineId,
                        principalTable: "OrdiniFornitore",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RigheArrivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArrivoId = table.Column<int>(type: "integer", nullable: false),
                    RigaOrdineId = table.Column<int>(type: "integer", nullable: false),
                    Quantita = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    CostoUnitario = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    MovimentoId = table.Column<int>(type: "integer", nullable: true),
                    CostoCommessaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RigheArrivo", x => x.Id);
                    table.CheckConstraint("CK_RigheArrivo_Valori", "\"Quantita\" > 0 AND \"CostoUnitario\" >= 0");
                    table.ForeignKey(
                        name: "FK_RigheArrivo_ArriviMerce_ArrivoId",
                        column: x => x.ArrivoId,
                        principalTable: "ArriviMerce",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RigheArrivo_CostiCommessa_CostoCommessaId",
                        column: x => x.CostoCommessaId,
                        principalTable: "CostiCommessa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheArrivo_MovimentiMagazzino_MovimentoId",
                        column: x => x.MovimentoId,
                        principalTable: "MovimentiMagazzino",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RigheArrivo_RigheOrdineFornitore_RigaOrdineId",
                        column: x => x.RigaOrdineId,
                        principalTable: "RigheOrdineFornitore",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArriviMerce_AziendaId_OrdineId",
                table: "ArriviMerce",
                columns: new[] { "AziendaId", "OrdineId" });

            migrationBuilder.CreateIndex(
                name: "IX_ArriviMerce_CreatoDaId",
                table: "ArriviMerce",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ArriviMerce_ModificatoDaId",
                table: "ArriviMerce",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ArriviMerce_OrdineId",
                table: "ArriviMerce",
                column: "OrdineId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_AziendaId_Anno_Numero",
                table: "OrdiniFornitore",
                columns: new[] { "AziendaId", "Anno", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_AziendaId_FornitoreId",
                table: "OrdiniFornitore",
                columns: new[] { "AziendaId", "FornitoreId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_AziendaId_Stato_ConsegnaPrevista",
                table: "OrdiniFornitore",
                columns: new[] { "AziendaId", "Stato", "ConsegnaPrevista" });

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_CreatoDaId",
                table: "OrdiniFornitore",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_FornitoreId",
                table: "OrdiniFornitore",
                column: "FornitoreId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdiniFornitore_ModificatoDaId",
                table: "OrdiniFornitore",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheArrivo_ArrivoId",
                table: "RigheArrivo",
                column: "ArrivoId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheArrivo_CostoCommessaId",
                table: "RigheArrivo",
                column: "CostoCommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheArrivo_MovimentoId",
                table: "RigheArrivo",
                column: "MovimentoId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheArrivo_RigaOrdineId",
                table: "RigheArrivo",
                column: "RigaOrdineId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheOrdineFornitore_ArticoloId",
                table: "RigheOrdineFornitore",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheOrdineFornitore_CommessaId",
                table: "RigheOrdineFornitore",
                column: "CommessaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheOrdineFornitore_OrdineId",
                table: "RigheOrdineFornitore",
                column: "OrdineId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RigheArrivo");

            migrationBuilder.DropTable(
                name: "ArriviMerce");

            migrationBuilder.DropTable(
                name: "RigheOrdineFornitore");

            migrationBuilder.DropTable(
                name: "OrdiniFornitore");
        }
    }
}
