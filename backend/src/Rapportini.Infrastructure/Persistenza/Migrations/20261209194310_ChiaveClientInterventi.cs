using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class ChiaveClientInterventi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ChiaveClient",
                table: "Interventi",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Interventi_ChiaveClient",
                table: "Interventi",
                column: "ChiaveClient",
                unique: true,
                filter: "\"ChiaveClient\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Interventi_ChiaveClient",
                table: "Interventi");

            migrationBuilder.DropColumn(
                name: "ChiaveClient",
                table: "Interventi");
        }
    }
}
