using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class AddChiusuraLavoriDaInterventi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Riaperta",
                table: "LavoriDaFare",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<short>(
                name: "ModalitaChiusuraLavori",
                table: "Aziende",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddCheckConstraint(
                name: "CK_LavoriDaFare_ChiusoRiaperta",
                table: "LavoriDaFare",
                sql: "NOT (\"Chiuso\" AND \"Riaperta\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Aziende_ModalitaChiusuraLavori",
                table: "Aziende",
                sql: "\"ModalitaChiusuraLavori\" IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_LavoriDaFare_ChiusoRiaperta",
                table: "LavoriDaFare");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Aziende_ModalitaChiusuraLavori",
                table: "Aziende");

            migrationBuilder.DropColumn(
                name: "Riaperta",
                table: "LavoriDaFare");

            migrationBuilder.DropColumn(
                name: "ModalitaChiusuraLavori",
                table: "Aziende");
        }
    }
}
