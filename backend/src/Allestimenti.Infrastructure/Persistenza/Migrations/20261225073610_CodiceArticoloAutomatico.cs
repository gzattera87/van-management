using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Allestimenti.Infrastructure.Persistenza.Migrations
{
    /// <inheritdoc />
    public partial class CodiceArticoloAutomatico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Prefisso",
                table: "CategorieArticolo",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "UltimoNumero",
                table: "CategorieArticolo",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            // Prefisso delle categorie esistenti, ricavato dal nome (design D7): le prime 6 lettere; se sono già di
            // un'altra categoria della stessa azienda, le prime 5 più una lettera, poi le prime 4 più due.
            migrationBuilder.Sql("""
                DO $$
                DECLARE
                    categoria record;
                    base text;
                    scelto text;
                BEGIN
                    FOR categoria IN SELECT "Id", "AziendaId", "Nome" FROM "CategorieArticolo" ORDER BY "AziendaId", "Id" LOOP
                        base := regexp_replace(upper(public.immutable_unaccent(categoria."Nome")), '[^A-Z]', '', 'g');
                        IF base = '' THEN base := 'CAT'; END IF;

                        SELECT candidato INTO scelto
                        FROM (
                            SELECT left(base, 6) AS candidato, 0 AS passo, '' AS coda
                            UNION ALL
                            SELECT left(base, 5) || chr(a), 1, chr(a) FROM generate_series(65, 90) a
                            UNION ALL
                            SELECT left(base, 4) || chr(a) || chr(b), 2, chr(a) || chr(b)
                            FROM generate_series(65, 90) a, generate_series(65, 90) b
                        ) candidati
                        WHERE NOT EXISTS (SELECT 1 FROM "CategorieArticolo" c
                            WHERE c."AziendaId" = categoria."AziendaId" AND c."Prefisso" = candidato)
                        ORDER BY passo, coda
                        LIMIT 1;

                        UPDATE "CategorieArticolo" SET "Prefisso" = scelto WHERE "Id" = categoria."Id";
                    END LOOP;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Prefisso",
                table: "CategorieArticolo",
                type: "character varying(6)",
                maxLength: 6,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(6)",
                oldMaxLength: 6,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_CategorieArticolo_Prefisso",
                table: "CategorieArticolo",
                columns: new[] { "AziendaId", "Prefisso" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorieArticolo_Prefisso",
                table: "CategorieArticolo",
                sql: "\"Prefisso\" ~ '^[A-Z]{1,6}$'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_CategorieArticolo_UltimoNumero",
                table: "CategorieArticolo",
                sql: "\"UltimoNumero\" BETWEEN 0 AND 9999999999");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_CategorieArticolo_Prefisso",
                table: "CategorieArticolo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorieArticolo_Prefisso",
                table: "CategorieArticolo");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CategorieArticolo_UltimoNumero",
                table: "CategorieArticolo");

            migrationBuilder.DropColumn(
                name: "Prefisso",
                table: "CategorieArticolo");

            migrationBuilder.DropColumn(
                name: "UltimoNumero",
                table: "CategorieArticolo");
        }
    }
}
