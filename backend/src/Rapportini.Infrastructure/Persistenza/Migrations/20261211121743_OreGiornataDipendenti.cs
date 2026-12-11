using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class OreGiornataDipendenti : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "OreGiornata",
                table: "Dipendenti",
                type: "numeric(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 8m);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dipendenti_OreGiornata",
                table: "Dipendenti",
                sql: "\"OreGiornata\" > 0 AND \"OreGiornata\" <= 24");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Dipendenti_OreGiornata",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "OreGiornata",
                table: "Dipendenti");
        }
    }
}
