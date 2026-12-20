using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Veicoli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Veicoli",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Targa = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    Telaio = table.Column<string>(type: "character varying(17)", maxLength: 17, nullable: true),
                    Marca = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Modello = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Versione = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Anno = table.Column<short>(type: "smallint", nullable: true),
                    MassaMassimaKg = table.Column<int>(type: "integer", nullable: true),
                    MassaInOrdineDiMarciaKg = table.Column<int>(type: "integer", nullable: true),
                    PostiOmologati = table.Column<short>(type: "smallint", nullable: true),
                    Chilometri = table.Column<int>(type: "integer", nullable: true),
                    ChilometriAl = table.Column<DateOnly>(type: "date", nullable: true),
                    Proprieta = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    ProprietarioId = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Veicoli", x => x.Id);
                    table.UniqueConstraint("AK_Veicoli_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.CheckConstraint("CK_Veicoli_Identificativo", "\"Targa\" IS NOT NULL OR \"Telaio\" IS NOT NULL");
                    table.CheckConstraint("CK_Veicoli_Masse", "\"MassaInOrdineDiMarciaKg\" < \"MassaMassimaKg\"");
                    table.CheckConstraint("CK_Veicoli_Proprietario", "(\"Proprieta\" = 1) = (\"ProprietarioId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_Veicoli_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Veicoli_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Veicoli_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Veicoli_Soggetti_AziendaId_ProprietarioId",
                        columns: x => new { x.AziendaId, x.ProprietarioId },
                        principalTable: "Soggetti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProprietaVeicoli",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VeicoloId = table.Column<int>(type: "integer", nullable: false),
                    SoggettoId = table.Column<int>(type: "integer", nullable: false),
                    Dal = table.Column<DateOnly>(type: "date", nullable: false),
                    Al = table.Column<DateOnly>(type: "date", nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProprietaVeicoli", x => x.Id);
                    table.CheckConstraint("CK_ProprietaVeicoli_Periodo", "\"Al\" >= \"Dal\"");
                    table.ForeignKey(
                        name: "FK_ProprietaVeicoli_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProprietaVeicoli_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProprietaVeicoli_Soggetti_SoggettoId",
                        column: x => x.SoggettoId,
                        principalTable: "Soggetti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProprietaVeicoli_Veicoli_VeicoloId",
                        column: x => x.VeicoloId,
                        principalTable: "Veicoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProprietaVeicoli_CreatoDaId",
                table: "ProprietaVeicoli",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ProprietaVeicoli_ModificatoDaId",
                table: "ProprietaVeicoli",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ProprietaVeicoli_SoggettoId",
                table: "ProprietaVeicoli",
                column: "SoggettoId");

            migrationBuilder.CreateIndex(
                name: "IX_ProprietaVeicoli_VeicoloId",
                table: "ProprietaVeicoli",
                column: "VeicoloId");

            migrationBuilder.CreateIndex(
                name: "UX_ProprietaVeicoli_Aperta",
                table: "ProprietaVeicoli",
                column: "VeicoloId",
                unique: true,
                filter: "\"Al\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Veicoli_AziendaId_ProprietarioId",
                table: "Veicoli",
                columns: new[] { "AziendaId", "ProprietarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_Veicoli_AziendaId_Targa",
                table: "Veicoli",
                columns: new[] { "AziendaId", "Targa" },
                unique: true,
                filter: "\"Attivo\" AND \"Targa\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Veicoli_AziendaId_Telaio",
                table: "Veicoli",
                columns: new[] { "AziendaId", "Telaio" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Veicoli_CreatoDaId",
                table: "Veicoli",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_Veicoli_ModificatoDaId",
                table: "Veicoli",
                column: "ModificatoDaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProprietaVeicoli");

            migrationBuilder.DropTable(
                name: "Veicoli");
        }
    }
}
