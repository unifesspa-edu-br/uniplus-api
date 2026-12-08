using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RenomeiaFaseDaListaDeEsperaParaConfirmacaoDeInteresse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            TrocarCodigo(migrationBuilder, "LISTA_ESPERA", "CONFIRMACAO_INTERESSE_LISTA_ESPERA", NomeAntigo, NomeNovo, DescricaoAntiga, DescricaoNova);

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase",
                sql: "codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'CONFIRMACAO_INTERESSE_LISTA_ESPERA', 'CHAMADA')");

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

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            migrationBuilder.DropCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases");

            TrocarCodigo(migrationBuilder, "CONFIRMACAO_INTERESSE_LISTA_ESPERA", "LISTA_ESPERA", NomeNovo, NomeAntigo, DescricaoNova, DescricaoAntiga);

            migrationBuilder.AddCheckConstraint(
                name: "ck_tipos_de_fase_codigo_canonico",
                schema: "configuracao",
                table: "tipos_de_fase",
                sql: "codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_antecessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "antecessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'LISTA_ESPERA', 'CHAMADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_precedencias_entre_fases_sucessora_canonica",
                schema: "configuracao",
                table: "precedencias_entre_fases",
                sql: "sucessora_codigo IN ('INSCRICAO', 'SOLICITACAO_ISENCAO', 'HOMOLOGACAO_INSCRICOES', 'ENSALAMENTO', 'AVALIACAO', 'CLASSIFICACAO', 'RESULTADO_FINAL', 'HABILITACAO', 'HETEROIDENTIFICACAO', 'AVALIACAO_BIOPSICOSSOCIAL', 'MATRICULA', 'HOMOLOGACAO_RESULTADO_FINAL', 'LISTA_ESPERA', 'CHAMADA')");
        }
        private const string NomeAntigo = "Lista de espera";
        private const string NomeNovo = "Confirmação de interesse da lista de espera";
        private const string DescricaoAntiga = "Fila de candidatos classificados além das vagas, convocados conforme as vagas são liberadas.";
        private const string DescricaoNova = "Etapa em que a pessoa candidata da lista de espera confirma o interesse em continuar concorrendo";

        private static void TrocarCodigo(MigrationBuilder migrationBuilder, string anterior, string novo, string nomeAnterior, string nomeNovo, string descricaoAnterior, string descricaoNova)
        {
            AtualizarCadastroEProcessosEmRascunho(migrationBuilder, anterior, novo, nomeAnterior, nomeNovo, descricaoAnterior, descricaoNova);
            AtualizarDocumentosDeRascunho(migrationBuilder, anterior, novo, nomeAnterior, nomeNovo);
            AtualizarModelosDeFormulario(migrationBuilder, anterior, novo);
        }

        private static void AtualizarCadastroEProcessosEmRascunho(MigrationBuilder migrationBuilder, string anterior, string novo, string nomeAnterior, string nomeNovo, string descricaoAnterior, string descricaoNova)
        {
            migrationBuilder.Sql(string.Format(System.Globalization.CultureInfo.InvariantCulture, SqlCadastroEProcessosEmRascunho, anterior, novo, nomeAnterior, nomeNovo, descricaoAnterior, descricaoNova));
        }

        private static void AtualizarDocumentosDeRascunho(MigrationBuilder migrationBuilder, string anterior, string novo, string nomeAnterior, string nomeNovo)
        {
            migrationBuilder.Sql(string.Format(System.Globalization.CultureInfo.InvariantCulture, SqlDocumentosDeRascunho, anterior, novo, nomeAnterior, nomeNovo));
        }

        private static void AtualizarModelosDeFormulario(MigrationBuilder migrationBuilder, string anterior, string novo)
        {
            migrationBuilder.Sql(string.Format(System.Globalization.CultureInfo.InvariantCulture, SqlModelosDeFormulario, anterior, novo));
        }
        private const string SqlCadastroEProcessosEmRascunho = """
                UPDATE configuracao.tipos_de_fase SET codigo = '{1}',
                    nome = CASE WHEN nome = '{2}' THEN '{3}' ELSE nome END,
                    descricao = CASE WHEN descricao = '{4}' THEN '{5}' ELSE descricao END WHERE codigo = '{0}';
                UPDATE configuracao.precedencias_entre_fases SET antecessora_codigo = '{1}' WHERE antecessora_codigo = '{0}';
                UPDATE configuracao.precedencias_entre_fases SET sucessora_codigo = '{1}' WHERE sucessora_codigo = '{0}';
                UPDATE configuracao.dados_do_candidato SET fase_de_disponibilidade = '{1}' WHERE fase_de_disponibilidade = '{0}';
                UPDATE selecao.fases_cronograma f SET codigo = '{1}', tipo_fase_nome = CASE WHEN tipo_fase_nome = '{2}' THEN '{3}' ELSE tipo_fase_nome END
                FROM selecao.processos_seletivos p WHERE p.id = f.processo_seletivo_id AND p.situacao = 'RASCUNHO' AND f.codigo = '{0}';
                UPDATE selecao.etapas_processo e SET fase_codigo = '{1}'
                FROM selecao.processos_seletivos p WHERE p.id = e.processo_seletivo_id AND p.situacao = 'RASCUNHO' AND e.fase_codigo = '{0}';
                """;

        private const string SqlDocumentosDeRascunho = """
                WITH RECURSIVE fases AS (
                    SELECT r.id, f.ordem
                    FROM selecao.rascunhos_processos_seletivos r
                    CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(r.documento #> ARRAY['cronograma', 'fases']) = 'array'
                        THEN r.documento #> ARRAY['cronograma', 'fases'] ELSE '[]'::jsonb END) WITH ORDINALITY f(fase, ordem)
                    WHERE f.fase ->> 'tipoFaseCodigo' = '{0}'
                ), numerados AS (
                    SELECT id, ordem, row_number() OVER (PARTITION BY id ORDER BY ordem) AS numero FROM fases
                ), alterados AS (
                    SELECT r.id, r.documento AS original, r.documento AS conteudo, 0::bigint AS numero
                    FROM selecao.rascunhos_processos_seletivos r WHERE EXISTS (SELECT 1 FROM fases f WHERE f.id = r.id)
                    UNION ALL
                    SELECT a.id, a.original,
                        jsonb_set(CASE WHEN a.conteudo #>> ARRAY['cronograma', 'fases', (n.ordem - 1)::text, 'tipoFaseNome'] = '{2}'
                            THEN jsonb_set(a.conteudo, ARRAY['cronograma', 'fases', (n.ordem - 1)::text, 'tipoFaseNome'], to_jsonb('{3}'::text))
                            ELSE a.conteudo END,
                        ARRAY['cronograma', 'fases', (n.ordem - 1)::text, 'tipoFaseCodigo'], to_jsonb('{1}'::text)), n.numero
                    FROM alterados a JOIN numerados n ON n.id = a.id AND n.numero = a.numero + 1
                ), finais AS (
                    SELECT DISTINCT ON (id) id, original, conteudo FROM alterados ORDER BY id, numero DESC
                )
                UPDATE selecao.rascunhos_processos_seletivos r SET documento = f.conteudo, revisao = r.revisao + 1
                FROM finais f WHERE r.id = f.id AND r.documento = f.original AND r.documento IS DISTINCT FROM f.conteudo;
                """;

        private const string SqlModelosDeFormulario = """
                WITH RECURSIVE documentos AS (
                    SELECT m.id, ARRAY['documentosExigidos', (d.ordem - 1)::text] AS caminho, d.documento
                    FROM configuracao.modelos_formulario m
                    CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(m.conteudo -> 'documentosExigidos') = 'array'
                        THEN m.conteudo -> 'documentosExigidos' ELSE '[]'::jsonb END) WITH ORDINALITY d(documento, ordem)
                    UNION ALL
                    SELECT m.id, ARRAY['gruposDeDocumentos', (g.ordem - 1)::text, 'documentos', (d.ordem - 1)::text], d.documento
                    FROM configuracao.modelos_formulario m
                    CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(m.conteudo -> 'gruposDeDocumentos') = 'array'
                        THEN m.conteudo -> 'gruposDeDocumentos' ELSE '[]'::jsonb END) WITH ORDINALITY g(grupo, ordem)
                    CROSS JOIN LATERAL jsonb_array_elements(CASE WHEN jsonb_typeof(g.grupo -> 'documentos') = 'array'
                        THEN g.grupo -> 'documentos' ELSE '[]'::jsonb END) WITH ORDINALITY d(documento, ordem)
                ), caminhos AS (
                    SELECT d.id, d.caminho || p.caminho AS caminho
                    FROM documentos d
                    CROSS JOIN (VALUES (ARRAY['faseCodigo']), (ARRAY['prazoDeEmissao', 'referencia', 'faseCodigo']),
                        (ARRAY['validade', 'referencia', 'faseCodigo'])) AS p(caminho)
                    WHERE d.documento #>> p.caminho = '{0}'
                ), numerados AS (
                    SELECT id, caminho, row_number() OVER (PARTITION BY id ORDER BY caminho) AS numero FROM caminhos
                ), alterados AS (
                    SELECT m.id, m.conteudo AS original, m.conteudo, 0::bigint AS numero
                    FROM configuracao.modelos_formulario m WHERE EXISTS (SELECT 1 FROM caminhos c WHERE c.id = m.id)
                    UNION ALL
                    SELECT a.id, a.original, jsonb_set(a.conteudo, n.caminho, to_jsonb('{1}'::text)), n.numero
                    FROM alterados a JOIN numerados n ON n.id = a.id AND n.numero = a.numero + 1
                ), finais AS (
                    SELECT DISTINCT ON (id) id, original, conteudo FROM alterados ORDER BY id, numero DESC
                )
                UPDATE configuracao.modelos_formulario m SET conteudo = f.conteudo
                FROM finais f WHERE m.id = f.id AND m.conteudo = f.original AND m.conteudo IS DISTINCT FROM f.conteudo;
                """;

    }
}
