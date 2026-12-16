using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaCondicaoDoPublicoDaEtapa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "condicao_do_publico",
                schema: "selecao",
                table: "etapas_processo",
                type: "jsonb",
                nullable: true,
                comment: "Condição de público da etapa (jsonb, mesmo conversor das demais condições)");

            migrationBuilder.AlterColumn<bool>(
                name: "filtro_de_modalidades_declarado",
                schema: "selecao",
                table: "bancas",
                type: "boolean",
                nullable: false,
                comment: "Indica se a banca declarou as modalidades da convocação que atende; a ausência preserva declarações históricas e não determina sua competência.",
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldComment: "Indica se a banca declarou as modalidades da convocação que atende; sem declaração, atende todas, e declarada sem modalidades não atende nenhuma.");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "condicao_do_publico",
                schema: "selecao",
                table: "etapas_processo");

            migrationBuilder.AlterColumn<bool>(
                name: "filtro_de_modalidades_declarado",
                schema: "selecao",
                table: "bancas",
                type: "boolean",
                nullable: false,
                comment: "Indica se a banca declarou as modalidades da convocação que atende; sem declaração, atende todas, e declarada sem modalidades não atende nenhuma.",
                oldClrType: typeof(bool),
                oldType: "boolean",
                oldComment: "Indica se a banca declarou as modalidades da convocação que atende; a ausência preserva declarações históricas e não determina sua competência.");
        }
    }
}
