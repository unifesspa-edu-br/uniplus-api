using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AcrescentaAsRegrasDaSegundaOpcaoAoCatalogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A AdicionaORegistroDoCalculoDaClassificacao acrescenta as mesmas linhas: a que rodar depois só confere a definição.
            migrationBuilder.Sql("""
                DO $migration$
                DECLARE
                    regra record;
                BEGIN
                    FOR regra IN SELECT * FROM (VALUES
                        ('d0a00000-0000-7000-8000-000000000054'::uuid,
                         'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA', 'v2', 'REGRA_ORDEM_ALOCACAO', '{}'::jsonb,
                         '["processam-se as 1ªs opções de todos os cursos, cada vaga na própria modalidade","a vaga que sobra é oferecida à 2ª opção, na mesma modalidade, com a mesma ordem de ocupação e de classificação da 1ª opção","ninguém classificado na 1ª opção perde a vaga","o remanejamento só alcança a vaga que sobra depois das duas opções, no momento declarado pelo processo","quem não é classificado em nenhuma opção vai à lista de espera do curso que indicou, com a 1ª opção antes da 2ª"]'::jsonb,
                         'UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital',
                         '21ca3428453518e0bd62e3d1319379bf35186d7812b39d0ae97c15472b156c4d'),
                        ('d0a00000-0000-7000-8000-000000000055'::uuid,
                         'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO', 'v1', 'REGRA_MOMENTO_REMANEJAMENTO', '{}'::jsonb,
                         '["a vaga só é remanejada depois de oferecida às duas opções, em todos os cursos","a vaga remanejada é oferecida primeiro às pessoas de 1ª opção e depois às de 2ª","os destinos são tentados na ordem do quadro de remanejamento do processo"]'::jsonb,
                         'UNI-REQ-0045, processamento da 1ª opção antes da 2ª; ordem declarada pelo processo no edital',
                         '9e2cbb7589ab2020222db0455e695714ed94ffe6cf1e948e3e7fdadf7cf8be02')
                    ) AS entradas(id, codigo, versao, tipo, declaracao, invariantes, base_legal, hash)
                    LOOP
                        IF EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao
                              AND (existente.tipo IS DISTINCT FROM regra.tipo
                                OR existente.declaracao_da_regra IS DISTINCT FROM regra.declaracao
                                OR existente.invariantes IS DISTINCT FROM regra.invariantes
                                OR existente.base_legal IS DISTINCT FROM regra.base_legal
                                OR existente.hash IS DISTINCT FROM regra.hash)) THEN
                            RAISE EXCEPTION 'Definição divergente para a regra % versão %', regra.codigo, regra.versao;
                        END IF;
                        INSERT INTO selecao.regras_do_catalogo
                            (id, codigo, versao, tipo, declaracao_da_regra, invariantes, base_legal, hash, created_at, updated_at)
                        SELECT regra.id, regra.codigo, regra.versao, regra.tipo, regra.declaracao, regra.invariantes,
                               regra.base_legal, regra.hash, '2026-01-01 00:00:00+00'::timestamptz, NULL
                        WHERE NOT EXISTS (SELECT 1 FROM selecao.regras_do_catalogo existente
                            WHERE existente.codigo = regra.codigo AND existente.versao = regra.versao);
                    END LOOP;
                END
                $migration$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // As regras ficam se há processo, que pode citá-las, ou se a tabela do cálculo existe, porque a migration que a cria também as inclui.
            migrationBuilder.Sql("""
                DELETE FROM selecao.regras_do_catalogo
                WHERE ((codigo = 'ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA' AND versao = 'v2')
                    OR (codigo = 'REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO' AND versao = 'v1'))
                  AND to_regclass('selecao.calculos_da_classificacao') IS NULL
                  AND NOT EXISTS (SELECT 1 FROM selecao.processos_seletivos);
                """);
        }
    }
}
