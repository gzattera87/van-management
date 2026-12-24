using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class Listini : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ListinoId",
                table: "Soggetti",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ArticoloId",
                table: "RigheFattura",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ListinoId",
                table: "Preventivi",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ListinoId",
                table: "Fatture",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ListinoId",
                table: "Commesse",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ListiniVendita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AziendaId = table.Column<int>(type: "integer", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Descrizione = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Attivo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CreatoDaId = table.Column<int>(type: "integer", nullable: true),
                    ModificatoDaId = table.Column<int>(type: "integer", nullable: true),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListiniVendita", x => x.Id);
                    table.UniqueConstraint("AK_ListiniVendita_AziendaId_Id", x => new { x.AziendaId, x.Id });
                    table.ForeignKey(
                        name: "FK_ListiniVendita_Aziende_AziendaId",
                        column: x => x.AziendaId,
                        principalTable: "Aziende",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PrezziListinoVendita",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ListinoId = table.Column<int>(type: "integer", nullable: false),
                    ArticoloId = table.Column<int>(type: "integer", nullable: false),
                    Prezzo = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CreatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ModificatoIl = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrezziListinoVendita", x => x.Id);
                    table.CheckConstraint("CK_PrezziListinoVendita_Prezzo", "\"Prezzo\" >= 0");
                    table.ForeignKey(
                        name: "FK_PrezziListinoVendita_Articoli_ArticoloId",
                        column: x => x.ArticoloId,
                        principalTable: "Articoli",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PrezziListinoVendita_ListiniVendita_ListinoId",
                        column: x => x.ListinoId,
                        principalTable: "ListiniVendita",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Soggetti_AziendaId_ListinoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ListinoId" });

            migrationBuilder.CreateIndex(
                name: "IX_RigheFattura_ArticoloId",
                table: "RigheFattura",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_Preventivi_AziendaId_ListinoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "ListinoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fatture_AziendaId_ListinoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "ListinoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Commesse_AziendaId_ListinoId",
                table: "Commesse",
                columns: new[] { "AziendaId", "ListinoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ListiniVendita_AziendaId_Nome",
                table: "ListiniVendita",
                columns: new[] { "AziendaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrezziListinoVendita_ArticoloId",
                table: "PrezziListinoVendita",
                column: "ArticoloId");

            migrationBuilder.CreateIndex(
                name: "IX_PrezziListinoVendita_ListinoId_ArticoloId",
                table: "PrezziListinoVendita",
                columns: new[] { "ListinoId", "ArticoloId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Commesse_ListiniVendita_AziendaId_ListinoId",
                table: "Commesse",
                columns: new[] { "AziendaId", "ListinoId" },
                principalTable: "ListiniVendita",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Fatture_ListiniVendita_AziendaId_ListinoId",
                table: "Fatture",
                columns: new[] { "AziendaId", "ListinoId" },
                principalTable: "ListiniVendita",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Preventivi_ListiniVendita_AziendaId_ListinoId",
                table: "Preventivi",
                columns: new[] { "AziendaId", "ListinoId" },
                principalTable: "ListiniVendita",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RigheFattura_Articoli_ArticoloId",
                table: "RigheFattura",
                column: "ArticoloId",
                principalTable: "Articoli",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Soggetti_ListiniVendita_AziendaId_ListinoId",
                table: "Soggetti",
                columns: new[] { "AziendaId", "ListinoId" },
                principalTable: "ListiniVendita",
                principalColumns: new[] { "AziendaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Commesse_ListiniVendita_AziendaId_ListinoId",
                table: "Commesse");

            migrationBuilder.DropForeignKey(
                name: "FK_Fatture_ListiniVendita_AziendaId_ListinoId",
                table: "Fatture");

            migrationBuilder.DropForeignKey(
                name: "FK_Preventivi_ListiniVendita_AziendaId_ListinoId",
                table: "Preventivi");

            migrationBuilder.DropForeignKey(
                name: "FK_RigheFattura_Articoli_ArticoloId",
                table: "RigheFattura");

            migrationBuilder.DropForeignKey(
                name: "FK_Soggetti_ListiniVendita_AziendaId_ListinoId",
                table: "Soggetti");

            migrationBuilder.DropTable(
                name: "PrezziListinoVendita");

            migrationBuilder.DropTable(
                name: "ListiniVendita");

            migrationBuilder.DropIndex(
                name: "IX_Soggetti_AziendaId_ListinoId",
                table: "Soggetti");

            migrationBuilder.DropIndex(
                name: "IX_RigheFattura_ArticoloId",
                table: "RigheFattura");

            migrationBuilder.DropIndex(
                name: "IX_Preventivi_AziendaId_ListinoId",
                table: "Preventivi");

            migrationBuilder.DropIndex(
                name: "IX_Fatture_AziendaId_ListinoId",
                table: "Fatture");

            migrationBuilder.DropIndex(
                name: "IX_Commesse_AziendaId_ListinoId",
                table: "Commesse");

            migrationBuilder.DropColumn(
                name: "ListinoId",
                table: "Soggetti");

            migrationBuilder.DropColumn(
                name: "ArticoloId",
                table: "RigheFattura");

            migrationBuilder.DropColumn(
                name: "ListinoId",
                table: "Preventivi");

            migrationBuilder.DropColumn(
                name: "ListinoId",
                table: "Fatture");

            migrationBuilder.DropColumn(
                name: "ListinoId",
                table: "Commesse");
        }
    }
}
