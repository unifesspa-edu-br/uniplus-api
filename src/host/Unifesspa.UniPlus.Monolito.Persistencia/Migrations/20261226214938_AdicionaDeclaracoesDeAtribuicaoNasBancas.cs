using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionaDeclaracoesDeAtribuicaoNasBancas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("SET LOCAL lock_timeout = '5s';");

            migrationBuilder.AddColumn<string>(
                name: "tipo_ato_referencia_analise",
                schema: "selecao",
                table: "processos_seletivos",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true,
                comment: "Tipo de ato de referência das análises das chamadas.");

            migrationBuilder.AddColumn<string>(
                name: "banca_que_julga_o_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "text",
                nullable: true,
                comment: "Banca que julga o recurso contra a decisão desta banca. Códigos: PROPRIA_BANCA, OUTRA_BANCA_DA_ANALISE.");

            migrationBuilder.AddColumn<string>(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "text",
                nullable: true,
                comment: "Critério declarado para atribuição do recurso. Códigos: QUEM_AVALIOU, SOMENTE_OUTRO_AVALIADOR, SEM_PREFERENCIA.");

            migrationBuilder.AddColumn<bool>(
                name: "presidencia_pode_redesignar_analise",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "boolean",
                nullable: true,
                comment: "Indica se a presidência pode redesignar a análise.");

            migrationBuilder.AddColumn<bool>(
                name: "presidencia_pode_redesignar_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "boolean",
                nullable: true,
                comment: "Indica se a presidência pode redesignar o recurso.");

            migrationBuilder.AddColumn<string>(
                name: "banca_que_julga_o_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "text",
                nullable: true,
                comment: "Banca que julga o recurso contra a decisão desta banca. Códigos: PROPRIA_BANCA, OUTRA_BANCA_DA_ANALISE.");

            migrationBuilder.AddColumn<string>(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "text",
                nullable: true,
                comment: "Critério declarado para atribuição do recurso. Códigos: QUEM_AVALIOU, SOMENTE_OUTRO_AVALIADOR, SEM_PREFERENCIA.");

            migrationBuilder.AddColumn<bool>(
                name: "presidencia_pode_redesignar_analise",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "boolean",
                nullable: true,
                comment: "Indica se a presidência pode redesignar a análise.");

            migrationBuilder.AddColumn<bool>(
                name: "presidencia_pode_redesignar_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "boolean",
                nullable: true,
                comment: "Indica se a presidência pode redesignar o recurso.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_banca_que_julga_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "banca_que_julga_o_recurso IS NULL OR banca_que_julga_o_recurso IN ('PROPRIA_BANCA', 'OUTRA_BANCA_DA_ANALISE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_requeridas_criterio_atribuicao_recurso",
                schema: "selecao",
                table: "bancas_requeridas",
                sql: "criterio_atribuicao_do_recurso IS NULL OR criterio_atribuicao_do_recurso IN ('QUEM_AVALIOU', 'SOMENTE_OUTRO_AVALIADOR', 'SEM_PREFERENCIA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_banca_que_julga_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "banca_que_julga_o_recurso IS NULL OR banca_que_julga_o_recurso IN ('PROPRIA_BANCA', 'OUTRA_BANCA_DA_ANALISE')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_bancas_da_etapa_criterio_atribuicao_recurso",
                schema: "selecao",
                table: "bancas_da_etapa",
                sql: "criterio_atribuicao_do_recurso IS NULL OR criterio_atribuicao_do_recurso IN ('QUEM_AVALIOU', 'SOMENTE_OUTRO_AVALIADOR', 'SEM_PREFERENCIA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_requeridas_banca_que_julga_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_requeridas_criterio_atribuicao_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_da_etapa_banca_que_julga_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropCheckConstraint(
                name: "ck_bancas_da_etapa_criterio_atribuicao_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropColumn(
                name: "tipo_ato_referencia_analise",
                schema: "selecao",
                table: "processos_seletivos");

            migrationBuilder.DropColumn(
                name: "banca_que_julga_o_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "presidencia_pode_redesignar_analise",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "presidencia_pode_redesignar_recurso",
                schema: "selecao",
                table: "bancas_requeridas");

            migrationBuilder.DropColumn(
                name: "banca_que_julga_o_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropColumn(
                name: "criterio_atribuicao_do_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropColumn(
                name: "presidencia_pode_redesignar_analise",
                schema: "selecao",
                table: "bancas_da_etapa");

            migrationBuilder.DropColumn(
                name: "presidencia_pode_redesignar_recurso",
                schema: "selecao",
                table: "bancas_da_etapa");
        }
    }
}
