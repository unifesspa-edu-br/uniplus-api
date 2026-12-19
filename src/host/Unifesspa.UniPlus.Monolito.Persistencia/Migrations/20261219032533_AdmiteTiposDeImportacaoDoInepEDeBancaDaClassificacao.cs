using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdmiteTiposDeImportacaoDoInepEDeBancaDaClassificacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_banca_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "configuracao",
                table: "tipos_de_banca",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_fase_codigo_do_vocabulario",
                schema: "configuracao",
                table: "tipos_de_fase",
                sql: "codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'IMPORTACAO_NOTAS_INEP', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_banca_codigo_do_vocabulario",
                schema: "configuracao",
                table: "tipos_de_banca",
                sql: "codigo IN ('BANCA_ANALISE_DOCUMENTAL', 'BANCA_ENTREVISTA', 'BANCA_CORRECAO_REDACOES', 'BANCA_ANALISE_RECURSOS', 'BANCA_HETEROIDENTIFICACAO', 'BANCA_BIOPSICOSSOCIAL', 'BANCA_HOMOLOGACAO_INSCRICOES', 'BANCA_IMPORTACAO_NOTAS_INEP', 'BANCA_IMPORTACAO_CANDIDATOS', 'BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA', 'BANCA_PRE_ANALISE_DOCUMENTAL', 'BANCA_AVALIACAO_CLASSIFICACAO')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_do_vocabulario",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "antecessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'IMPORTACAO_NOTAS_INEP', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_do_vocabulario",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "sucessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'IMPORTACAO_NOTAS_INEP', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_fase_codigo_do_vocabulario",
                schema: "configuracao",
                table: "tipos_de_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_banca_codigo_do_vocabulario",
                schema: "configuracao",
                table: "tipos_de_banca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_do_vocabulario",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_do_vocabulario",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "configuracao",
                table: "tipos_de_banca",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_requeridas",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.");

            migrationBuilder.AlterColumn<string>(
                name: "codigo",
                schema: "selecao",
                table: "bancas_da_etapa",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                comment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL.",
                oldClrType: typeof(string),
                oldType: "character varying(60)",
                oldMaxLength: 60,
                oldComment: "Código do tipo de banca copiado do cadastro. Códigos: BANCA_ANALISE_DOCUMENTAL, BANCA_ENTREVISTA, BANCA_CORRECAO_REDACOES, BANCA_ANALISE_RECURSOS, BANCA_HETEROIDENTIFICACAO, BANCA_BIOPSICOSSOCIAL, BANCA_HOMOLOGACAO_INSCRICOES, BANCA_IMPORTACAO_NOTAS_INEP, BANCA_IMPORTACAO_CANDIDATOS, BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA, BANCA_PRE_ANALISE_DOCUMENTAL, BANCA_AVALIACAO_CLASSIFICACAO.");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase",
                sql: "codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_banca_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_banca",
                sql: "codigo IN ('BANCA_ANALISE_DOCUMENTAL', 'BANCA_ENTREVISTA', 'BANCA_CORRECAO_REDACOES', 'BANCA_ANALISE_RECURSOS', 'BANCA_HETEROIDENTIFICACAO', 'BANCA_BIOPSICOSSOCIAL', 'BANCA_HOMOLOGACAO_INSCRICOES', 'BANCA_IMPORTACAO_NOTAS_INEP', 'BANCA_IMPORTACAO_CANDIDATOS', 'BANCA_ANALISE_RECURSOS_SEGUNDA_INSTANCIA', 'BANCA_PRE_ANALISE_DOCUMENTAL')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "antecessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "sucessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");
        }
    }
}
