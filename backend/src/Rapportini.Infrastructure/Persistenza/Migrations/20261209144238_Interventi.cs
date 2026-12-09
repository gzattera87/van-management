using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Interventi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Interventi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    ClienteId = table.Column<int>(type: "integer", nullable: false),
                    IndirizzoClienteId = table.Column<int>(type: "integer", nullable: false),
                    MezzoId = table.Column<int>(type: "integer", nullable: true),
                    KmManuali = table.Column<decimal>(type: "numeric(8,1)", precision: 8, scale: 1, nullable: true),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    MinutiTotali = table.Column<int>(type: "integer", nullable: false),
                    KmTrasferta = table.Column<decimal>(type: "numeric(8,1)", precision: 8, scale: 1, nullable: true),
                    CostoKmApplicato = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    DistanzaMancante = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ImportoManodopera = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ImportoAttrezzature = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ImportoTrasferta = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ImportoTotale = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: false),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Interventi", x => x.Id);
                    table.UniqueConstraint("AK_Interventi_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Interventi_Importi", "\"ImportoManodopera\" >= 0 AND \"ImportoAttrezzature\" >= 0 AND \"ImportoTrasferta\" >= 0 AND \"ImportoTotale\" >= 0");
                    table.CheckConstraint("CK_Interventi_KmManuali", "\"KmManuali\" >= 0");
                    table.ForeignKey(
                        name: "FK_Interventi_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_Clienti_AziendaId_ClienteId",
                        columns: x => new { x.AziendaId, x.ClienteId },
                        principalTable: "Clienti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_IndirizziClienti_AziendaId_ClienteId_IndirizzoCl~",
                        columns: x => new { x.AziendaId, x.ClienteId, x.IndirizzoClienteId },
                        principalTable: "IndirizziClienti",
                        principalColumns: new[] { "AziendaId", "ClienteId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Interventi_Mezzi_AziendaId_MezzoId",
                        columns: x => new { x.AziendaId, x.MezzoId },
                        principalTable: "Mezzi",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RigheAttivita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InterventoId = table.Column<int>(type: "integer", nullable: false),
                    TipoAttivitaId = table.Column<int>(type: "integer", nullable: false),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TariffaApplicata = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Ordine = table.Column<short>(type: "smallint", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RigheAttivita", x => x.Id);
                    table.CheckConstraint("CK_RigheAttivita_Minuti", "\"Minuti\" > 0");
                    table.ForeignKey(
                        name: "FK_RigheAttivita_Interventi_InterventoId",
                        column: x => x.InterventoId,
                        principalTable: "Interventi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RigheAttivita_TipiAttivita_TipoAttivitaId",
                        column: x => x.TipoAttivitaId,
                        principalTable: "TipiAttivita",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UtilizziAttrezzature",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InterventoId = table.Column<int>(type: "integer", nullable: false),
                    AttrezzaturaId = table.Column<int>(type: "integer", nullable: false),
                    Quantita = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    TipoCostoApplicato = table.Column<short>(type: "smallint", nullable: false),
                    CostoApplicato = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Importo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UtilizziAttrezzature", x => x.Id);
                    table.CheckConstraint("CK_UtilizziAttrezzature_Quantita", "\"Quantita\" > 0");
                    table.ForeignKey(
                        name: "FK_UtilizziAttrezzature_Attrezzature_AttrezzaturaId",
                        column: x => x.AttrezzaturaId,
                        principalTable: "Attrezzature",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UtilizziAttrezzature_Interventi_InterventoId",
                        column: x => x.InterventoId,
                        principalTable: "Interventi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_AziendaId_ClienteId_IndirizzoClienteId",
                table: "Interventi",
                columns: new[] { "AziendaId", "ClienteId", "IndirizzoClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_AziendaId_Data_ClienteId",
                table: "Interventi",
                columns: new[] { "AziendaId", "Data", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_AziendaId_DipendenteId_Data",
                table: "Interventi",
                columns: new[] { "AziendaId", "DipendenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_AziendaId_MezzoId",
                table: "Interventi",
                columns: new[] { "AziendaId", "MezzoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_ClienteId",
                table: "Interventi",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_CreatoDaId",
                table: "Interventi",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Interventi_ModificatoDaId",
                table: "Interventi",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheAttivita_InterventoId",
                table: "RigheAttivita",
                column: "InterventoId");

            migrationBuilder.CreateIndex(
                name: "IX_RigheAttivita_TipoAttivitaId",
                table: "RigheAttivita",
                column: "TipoAttivitaId");

            migrationBuilder.CreateIndex(
                name: "IX_UtilizziAttrezzature_AttrezzaturaId",
                table: "UtilizziAttrezzature",
                column: "AttrezzaturaId");

            migrationBuilder.CreateIndex(
                name: "IX_UtilizziAttrezzature_InterventoId_AttrezzaturaId",
                table: "UtilizziAttrezzature",
                columns: new[] { "InterventoId", "AttrezzaturaId" },
                unique: true);

            // EF non esprime ON UPDATE: l'unione di clienti cambia ClienteId degli indirizzi e gli interventi
            // devono seguirli (il vincolo verso Clienti(AziendaId, Id) resta verificato sul cliente di destinazione).
            migrationBuilder.Sql("""
                ALTER TABLE "Interventi" DROP CONSTRAINT "FK_Interventi_IndirizziClienti_AziendaId_ClienteId_IndirizzoCl~";
                ALTER TABLE "Interventi" ADD CONSTRAINT "FK_Interventi_IndirizziClienti_AziendaId_ClienteId_IndirizzoCl~"
                    FOREIGN KEY ("AziendaId", "ClienteId", "IndirizzoClienteId")
                    REFERENCES "IndirizziClienti" ("AziendaId", "ClienteId", "Id")
                    ON DELETE RESTRICT ON UPDATE CASCADE;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RigheAttivita");

            migrationBuilder.DropTable(
                name: "UtilizziAttrezzature");

            migrationBuilder.DropTable(
                name: "Interventi");
        }
    }
}
