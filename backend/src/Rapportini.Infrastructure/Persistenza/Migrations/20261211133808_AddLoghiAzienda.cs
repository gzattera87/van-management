using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Rapportini.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class AddLoghiAzienda : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LoghiAzienda",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Contenuto = table.Column<byte[]>(type: "bytea", nullable: false),
                    TipoContenuto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Versione = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoghiAzienda", x => x.Id);
                    table.CheckConstraint("CK_LoghiAzienda_Dimensione", "octet_length(\"Contenuto\") BETWEEN 1 AND 524288");
                    table.CheckConstraint("CK_LoghiAzienda_Tipo", "\"TipoContenuto\" IN ('image/png', 'image/jpeg', 'image/webp')");
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Dipendenti_CreatoDaId",
                        column: x => x.CreatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoghiAzienda_Dipendenti_ModificatoDaId",
                        column: x => x.ModificatoDaId,
                        principalTable: "Dipendenti",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_AziendaId",
                table: "LoghiAzienda",
                column: "AziendaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_CreatoDaId",
                table: "LoghiAzienda",
                column: "CreatoDaId");

            migrationBuilder.CreateIndex(
                name: "IX_LoghiAzienda_ModificatoDaId",
                table: "LoghiAzienda",
                column: "ModificatoDaId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LoghiAzienda");
        }
    }
}
