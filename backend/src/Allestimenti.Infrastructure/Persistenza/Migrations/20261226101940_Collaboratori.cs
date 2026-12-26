using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Collaboratori : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "Rapporto",
                table: "Dipendenti",
                type: "smallint",
                nullable: false,
                defaultValue: (short)1);

            migrationBuilder.AddColumn<int>(
                name: "SoggettoId",
                table: "Dipendenti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CollaboratoreId",
                table: "CostiCommessa",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dipendenti_AziendaId_SoggettoId",
                table: "Dipendenti",
                columns: new[] { "AziendaId", "SoggettoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dipendenti_Collaboratore",
                table: "Dipendenti",
                sql: "(\"Rapporto\" = 2) = (\"SoggettoId\" IS NOT NULL) AND (\"Rapporto\" = 1 OR \"Ruolo\" = 2)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Dipendenti_Rapporto",
                table: "Dipendenti",
                sql: "\"Rapporto\" IN (1, 2)");

            migrationBuilder.CreateIndex(
                name: "IX_CostiCommessa_AziendaId_CollaboratoreId",
                table: "CostiCommessa",
                columns: new[] { "AziendaId", "CollaboratoreId" },
                filter: "\"CollaboratoreId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CostiCommessa_Collaboratore",
                table: "CostiCommessa",
                sql: "\"CollaboratoreId\" IS NULL OR (\"Tipo\" = 1 AND \"FornitoreId\" IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_CostiCommessa_Dipendenti_AziendaId_CollaboratoreId",
                table: "CostiCommessa",
                columns: new[] { "AziendaId", "CollaboratoreId" },
                principalTable: "Dipendenti",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Dipendenti_Soggetti_AziendaId_SoggettoId",
                table: "Dipendenti",
                columns: new[] { "AziendaId", "SoggettoId" },
                principalTable: "Soggetti",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CostiCommessa_Dipendenti_AziendaId_CollaboratoreId",
                table: "CostiCommessa");

            migrationBuilder.DropForeignKey(
                name: "FK_Dipendenti_Soggetti_AziendaId_SoggettoId",
                table: "Dipendenti");

            migrationBuilder.DropIndex(
                name: "IX_Dipendenti_AziendaId_SoggettoId",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dipendenti_Collaboratore",
                table: "Dipendenti");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Dipendenti_Rapporto",
                table: "Dipendenti");

            migrationBuilder.DropIndex(
                name: "IX_CostiCommessa_AziendaId_CollaboratoreId",
                table: "CostiCommessa");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CostiCommessa_Collaboratore",
                table: "CostiCommessa");

            migrationBuilder.DropColumn(
                name: "Rapporto",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "SoggettoId",
                table: "Dipendenti");

            migrationBuilder.DropColumn(
                name: "CollaboratoreId",
                table: "CostiCommessa");
        }
    }
}
