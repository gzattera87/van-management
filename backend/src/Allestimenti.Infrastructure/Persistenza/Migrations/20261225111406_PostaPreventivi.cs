using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class PostaPreventivi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ImpostazioniPosta",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Provider = table.Column<short>(type: "smallint", nullable: false),
                    Server = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Porta = table.Column<int>(type: "integer", nullable: false),
                    Utente = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    PasswordCifrata = table.Column<byte[]>(type: "bytea", nullable: false),
                    Mittente = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    NomeMittente = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Ccn = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImpostazioniPosta", x => x.Id);
                    table.CheckConstraint("CK_ImpostazioniPosta_Porta", "\"Porta\" IN (587, 465)");
                    table.ForeignKey(
                        name: "FK_ImpostazioniPosta_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImpostazioniPosta_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImpostazioniPosta_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InviiPreventivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PreventivoId = table.Column<int>(type: "integer", nullable: false),
                    Destinatario = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    Oggetto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InviiPreventivo", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InviiPreventivo_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InviiPreventivo_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InviiPreventivo_Preventivi_PreventivoId",
                        column: x => x.PreventivoId,
                        principalTable: "Preventivi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ImpostazioniPosta_AziendaId",
                table: "ImpostazioniPosta",
                column: "AziendaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ImpostazioniPosta_CreatoDaId",
                table: "ImpostazioniPosta",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_ImpostazioniPosta_ModificatoDaId",
                table: "ImpostazioniPosta",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_InviiPreventivo_CreatoDaId",
                table: "InviiPreventivo",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_InviiPreventivo_ModificatoDaId",
                table: "InviiPreventivo",
                column: "ModificatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_InviiPreventivo_PreventivoId",
                table: "InviiPreventivo",
                column: "PreventivoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImpostazioniPosta");

            migrationBuilder.DropTable(
                name: "InviiPreventivo");
        }
    }
}
