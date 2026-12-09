using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Promemoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PromemoriaAttivi",
                table: "Dipendenti",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "UltimoPromemoriaIl",
                table: "Dipendenti",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FusoOrario",
                table: "Aziende",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "Europe/Rome");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "OrarioPromemoria",
                table: "Aziende",
                type: "time",
                nullable: false,
                defaultValue: new TimeOnly(18, 30, 0));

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

            migrationBuilder.CreateIndex(
                name: "IX_DispositiviNotifiche_TokenFcm",
                table: "DispositiviNotifiche",
                column: "TokenFcm",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DispositiviNotifiche_UtenteId",
                table: "DispositiviNotifiche",
                column: "UtenteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DispositiviNotifiche");

            migrationBuilder.DropColumn(
                name: "PromemoriaAttivi",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "UltimoPromemoriaIl",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "FusoOrario",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "OrarioPromemoria",
                table: "Aziende");
        }
    }
}
