using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AceitaItemSemPapelNaChaveDoItemDoEdital : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_publicacoes_com_contexto_chave_do_item",
                schema: "selecao",
                table: "publicacoes_com_contexto");

            migrationBuilder.AddCheckConstraint(
                name: "ck_publicacoes_com_contexto_chave_do_item",
                schema: "selecao",
                table: "publicacoes_com_contexto",
                sql: "item_do_edital ~ '^(fase:|etapa:)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\\|[^|[:space:]]+\\|(PRELIMINAR|DEFINITIVO|-)$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_publicacoes_com_contexto_chave_do_item",
                schema: "selecao",
                table: "publicacoes_com_contexto");

            migrationBuilder.AddCheckConstraint(
                name: "ck_publicacoes_com_contexto_chave_do_item",
                schema: "selecao",
                table: "publicacoes_com_contexto",
                sql: "item_do_edital ~ '^(fase:|etapa:)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\\|[^|[:space:]]+\\|(PRELIMINAR|DEFINITIVO)$'");
        }
    }
}
