using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaCriterioDeAtribuicaoDoRecurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "text",
                nullable: true,
                comment: "A quem o recurso é encaminhado na banca em que uma só pessoa decide; ausente equivale a sem preferência. Códigos: PREFERIR_QUEM_AVALIOU, SOMENTE_OUTRO_AVALIADOR, SEM_PREFERENCIA.");

            migrationBuilder.AddColumn<string>(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "text",
                nullable: true,
                comment: "A quem o recurso é encaminhado na banca em que uma só pessoa decide; ausente equivale a sem preferência. Códigos: PREFERIR_QUEM_AVALIOU, SOMENTE_OUTRO_AVALIADOR, SEM_PREFERENCIA.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "criterio_atribuicao_do_recurso IS NULL OR criterio_atribuicao_do_recurso IN ('PREFERIR_QUEM_AVALIOU', 'SOMENTE_OUTRO_AVALIADOR', 'SEM_PREFERENCIA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "criterio_atribuicao_do_recurso IS NULL OR criterio_atribuicao_do_recurso IN ('PREFERIR_QUEM_AVALIOU', 'SOMENTE_OUTRO_AVALIADOR', 'SEM_PREFERENCIA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_requeridas_criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_da_etapa_criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropColumn(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");
        }
    }
}
