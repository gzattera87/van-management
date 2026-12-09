using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class ProposteSquadra : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProposteInterventi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    InterventoOrigineId = table.Column<int>(type: "integer", nullable: false),
                    DestinatarioId = table.Column<int>(type: "integer", nullable: false),
                    Stato = table.Column<short>(type: "smallint", nullable: false),
                    InterventoCreatoId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProposteInterventi", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProposteInterventi_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProposteInterventi_Dipendenti_AziendaId_DestinatarioId",
                        columns: x => new { x.AziendaId, x.DestinatarioId },
                        principalTable: "Dipendenti",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProposteInterventi_Interventi_AziendaId_InterventoOrigineId",
                        columns: x => new { x.AziendaId, x.InterventoOrigineId },
                        principalTable: "Interventi",
                        principalColumns: new[] { "AziendaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProposteInterventi_Interventi_InterventoCreatoId",
                        column: x => x.InterventoCreatoId,
                        principalTable: "Interventi",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProposteInterventi_AziendaId_DestinatarioId_Stato",
                table: "ProposteInterventi",
                columns: new[] { "AziendaId", "DestinatarioId", "Stato" });

            migrationBuilder.CreateIndex(
                name: "IX_ProposteInterventi_AziendaId_InterventoOrigineId",
                table: "ProposteInterventi",
                columns: new[] { "AziendaId", "InterventoOrigineId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProposteInterventi_InterventoCreatoId",
                table: "ProposteInterventi",
                column: "InterventoCreatoId");

            migrationBuilder.CreateIndex(
                name: "IX_ProposteInterventi_InterventoOrigineId_DestinatarioId",
                table: "ProposteInterventi",
                columns: new[] { "InterventoOrigineId", "DestinatarioId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProposteInterventi");
        }
    }
}
