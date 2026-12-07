using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaApresentacaoDosAnexosNoEdital : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nome_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ordem_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_documentos_a_publicar_apresentacao_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar",
                sql: "(ordem_no_edital IS NULL AND nome_no_edital IS NULL) OR (ordem_no_edital IS NOT NULL AND nome_no_edital IS NOT NULL AND finalidade = 'ANEXO_DO_EDITAL')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_documentos_a_publicar_apresentacao_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "nome_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar");

            migrationBuilder.DropColumn(
                name: "ordem_no_edital",
                schema: "selecao",
                table: "documentos_a_publicar");
        }
    }
}
