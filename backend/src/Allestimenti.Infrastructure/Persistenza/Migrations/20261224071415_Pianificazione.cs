using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Pianificazione : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LavoroPianificatoId",
                table: "RegistrazioniOre",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DipendentePreferitoId",
                table: "FasiCommessa",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DopoFaseId",
                table: "FasiCommessa",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EntroIl",
                table: "FasiCommessa",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "NonPrimaDel",
                table: "FasiCommessa",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "PromemoriaAttivi",
                table: "Dipendenti",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "TokenCalendario",
                table: "Dipendenti",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "UltimoPromemoriaIl",
                table: "Dipendenti",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "OrarioPromemoria",
                table: "Aziende",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(17, 30, 0));

            migrationBuilder.AddColumn<short>(
                name: "PostiOfficina",
                table: "Aziende",
                type: "smallint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DispositiviNotifiche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UtenteId = table.Column<int>(type: "integer", nullable: false),
                    TokenFcm = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    UserAgent = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    UltimoUsoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DispositiviNotifiche", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DispositiviNotifiche_Utenti_UtenteId",
                        column: x => x.UtenteId,
                        principalTable: "Utenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LavoriPianificati",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    FaseId = table.Column<int>(type: "integer", nullable: false),
                    DipendenteId = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    OraInizio = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    Minuti = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Sequenza = table.Column<int>(type: "integer", nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LavoriPianificati", x => x.Id);
                    table.CheckConstraint("CK_LavoriPianificati_Minuti", "\"Minuti\" > 0");
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Dipendenti_AziendaId_DipendenteId",
                        columns: x => new { x.AziendaId, x.DipendenteId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LavoriPianificati_FasiCommessa_FaseId",
                        column: x => x.FaseId,
                        principalTable: "FasiCommessa",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RegistrazioniOre_LavoroPianificatoId",
                table: "RegistrazioniOre",
                column: "LavoroPianificatoId");

            migrationBuilder.CreateIndex(
                name: "IX_FasiCommessa_DipendentePreferitoId",
                table: "FasiCommessa",
                column: "DipendentePreferitoId");

            migrationBuilder.CreateIndex(
                name: "IX_FasiCommessa_DopoFaseId",
                table: "FasiCommessa",
                column: "DopoFaseId");

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_TokenCalendario",
                table: "Dipendenti",
                column: "TokenCalendario",
                unique: true,
                filter: "\"TokenCalendario\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_PostiOfficina",
                table: "Aziende",
                sql: "\"PostiOfficina\" IS NULL OR \"PostiOfficina\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_DispositiviNotifiche_TokenFcm",
                table: "DispositiviNotifiche",
                column: "TokenFcm",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DispositiviNotifiche_UtenteId",
                table: "DispositiviNotifiche",
                column: "UtenteId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_Data",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_AziendaId_DipendenteId",
                table: "LavoriPianificati",
                columns: new[] { "AziendaId", "DipendenteId" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_CreatoDaId",
                table: "LavoriPianificati",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_DipendenteId_Data",
                table: "LavoriPianificati",
                columns: new[] { "DipendenteId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_FaseId",
                table: "LavoriPianificati",
                column: "FaseId");

            migrationBuilder.CreateIndex(
                name: "IX_LavoriPianificati_ModificatoDaId",
                table: "LavoriPianificati",
                column: "ModificatoDaId");

            migrationBuilder.AddForeignKey(
                name: "FK_FasiCommessa_Dipendenti_DipendentePreferitoId",
                table: "FasiCommessa",
                column: "DipendentePreferitoId",
                principalTable: "Dipendenti",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FasiCommessa_FasiCommessa_DopoFaseId",
                table: "FasiCommessa",
                column: "DopoFaseId",
                principalTable: "FasiCommessa",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrazioniOre_LavoriPianificati_LavoroPianificatoId",
                table: "RegistrazioniOre",
                column: "LavoroPianificatoId",
                principalTable: "LavoriPianificati",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FasiCommessa_Dipendenti_DipendentePreferitoId",
                table: "FasiCommessa");

            migrationBuilder.DropForeignKey(
                name: "FK_FasiCommessa_FasiCommessa_DopoFaseId",
                table: "FasiCommessa");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrazioniOre_LavoriPianificati_LavoroPianificatoId",
                table: "RegistrazioniOre");

            migrationBuilder.DropTable(
                name: "DispositiviNotifiche");

            migrationBuilder.DropTable(
                name: "LavoriPianificati");

            migrationBuilder.DropIndex(
                name: "IX_RegistrazioniOre_LavoroPianificatoId",
                table: "RegistrazioniOre");

            migrationBuilder.DropIndex(
                name: "IX_FasiCommessa_DipendentePreferitoId",
                table: "FasiCommessa");

            migrationBuilder.DropIndex(
                name: "IX_FasiCommessa_DopoFaseId",
                table: "FasiCommessa");

            migrationBuilder.DropIndex(
                name: "IX_Dipendenti_TokenCalendario",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_PostiOfficina",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "LavoroPianificatoId",
                table: "RegistrazioniOre");

            migrationBuilder.DropColumn(
                name: "DipendentePreferitoId",
                table: "FasiCommessa");

            migrationBuilder.DropColumn(
                name: "DopoFaseId",
                table: "FasiCommessa");

            migrationBuilder.DropColumn(
                name: "EntroIl",
                table: "FasiCommessa");

            migrationBuilder.DropColumn(
                name: "NonPrimaDel",
                table: "FasiCommessa");

            migrationBuilder.DropColumn(
                name: "PromemoriaAttivi",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "TokenCalendario",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "UltimoPromemoriaIl",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "OrarioPromemoria",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "PostiOfficina",
                table: "Aziende");
        }
    }
}
