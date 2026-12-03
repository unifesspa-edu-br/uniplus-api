using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class TrocaPerguntaDaValidadeDaCin : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM configuracao.dados_do_candidato
                    WHERE codigo = 'CIN_TEM_DATA_DE_VALIDADE'
                      AND ROW(tipo, origem, quantidade_de_valores, fonte_das_opcoes, formato, escopo,
                              fase_de_disponibilidade, fonte_do_valor, classificacao_protecao, finalidade_tratamento, hipotese_legal)
                          IS DISTINCT FROM ROW('SIM_OU_NAO', 'DECLARADO', 'VALOR_UNICO', NULL::text, NULL::text, 'CANDIDATO',
                              'INSCRICAO', 'CAMPO_FORMULARIO:CIN_TEM_DATA_DE_VALIDADE', 'PESSOAL',
                              'Identificação do candidato no processo seletivo.', 'CUMPRIMENTO_OBRIGACAO_LEGAL')) THEN
                    RAISE EXCEPTION 'O dado CIN_TEM_DATA_DE_VALIDADE já existe no catálogo com outra definição; ajuste o cadastro antes de atualizar.';
                END IF;
                IF EXISTS (SELECT 1 FROM configuracao.dados_do_candidato
                    WHERE codigo = 'IDADE_NA_DATA_DO_ENVIO'
                      AND ROW(tipo, origem, quantidade_de_valores, fonte_das_opcoes, formato, escopo,
                              fase_de_disponibilidade, fonte_do_valor, classificacao_protecao, finalidade_tratamento, hipotese_legal, dependencias)
                          IS DISTINCT FROM ROW('NUMERICO', 'CALCULADO', 'VALOR_UNICO', NULL::text, NULL::text, 'CANDIDATO',
                              'INSCRICAO', 'ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO', 'PESSOAL',
                              'Conferir a validade da CIN do candidato, que depende da idade dele na data do envio.', 'CUMPRIMENTO_OBRIGACAO_LEGAL', ARRAY['DATA_NASCIMENTO']::text[])) THEN
                    RAISE EXCEPTION 'O dado IDADE_NA_DATA_DO_ENVIO já existe no catálogo com outra definição; ajuste o cadastro antes de atualizar.';
                END IF;
            END $$;
            """);
        migrationBuilder.Sql("""
            INSERT INTO configuracao.dados_do_candidato
                (id, ativo, fonte_do_valor, quantidade_de_valores, classificacao_protecao, codigo, componente_exibicao,
                 created_at, created_by, dependencias, descricao, tipo, escopo, finalidade_tratamento, fonte_das_opcoes,
                 formato, hipotese_legal, nome, origem, fase_de_disponibilidade, regras_padrao, semeado_pelo_sistema,
                 updated_at, updated_by, protecao_aceita_em, protecao_aceita_por, protecao_ciclo, protecao_recomendada,
                 protecao_decidida_em, protecao_decidida_por, protecao_justificativa, protecao_manifestacao_desfavoravel,
                 protecao_manifestacoes_no_ciclo, protecao_manifestada_em, protecao_situacao, protecao_solicitada_em, protecao_solicitada_por)
            SELECT 'fa700000-0000-7000-8000-000000000084'::uuid, true, 'CAMPO_FORMULARIO:CIN_TEM_DATA_DE_VALIDADE',
                   'VALOR_UNICO', 'PESSOAL', 'CIN_TEM_DATA_DE_VALIDADE', NULL, '2026-01-01 00:00:00+00'::timestamptz,
                   NULL, ARRAY[]::text[], 'Se a CIN do candidato tem data de validade impressa.', 'SIM_OU_NAO', 'CANDIDATO',
                   'Identificação do candidato no processo seletivo.', NULL, NULL, 'CUMPRIMENTO_OBRIGACAO_LEGAL',
                   'A CIN tem data de validade', 'DECLARADO', 'INSCRICAO', '[]'::jsonb, true, NULL, NULL, NULL, NULL,
                   1, NULL, NULL, NULL, NULL, false, 0, NULL, 'PENDENTE', NULL, NULL
            WHERE NOT EXISTS (SELECT 1 FROM configuracao.dados_do_candidato WHERE codigo = 'CIN_TEM_DATA_DE_VALIDADE');
            """);
        migrationBuilder.Sql("""
            INSERT INTO configuracao.dados_do_candidato
                (id, ativo, fonte_do_valor, quantidade_de_valores, classificacao_protecao, codigo, componente_exibicao,
                 created_at, created_by, dependencias, descricao, tipo, escopo, finalidade_tratamento, fonte_das_opcoes,
                 formato, hipotese_legal, nome, origem, fase_de_disponibilidade, regras_padrao, semeado_pelo_sistema,
                 updated_at, updated_by, protecao_aceita_em, protecao_aceita_por, protecao_ciclo, protecao_recomendada,
                 protecao_decidida_em, protecao_decidida_por, protecao_justificativa, protecao_manifestacao_desfavoravel,
                 protecao_manifestacoes_no_ciclo, protecao_manifestada_em, protecao_situacao, protecao_solicitada_em, protecao_solicitada_por)
            SELECT 'fa700000-0000-7000-8000-000000000085'::uuid, true, 'ATRIBUTO_CANDIDATO:IDADE_NA_DATA_DO_ENVIO',
                   'VALOR_UNICO', 'PESSOAL', 'IDADE_NA_DATA_DO_ENVIO', NULL, '2026-01-01 00:00:00+00'::timestamptz,
                   NULL, ARRAY['DATA_NASCIMENTO']::text[], 'Idade em anos completos do candidato no dia do envio da inscrição, no fuso do período de inscrição, calculada pelo sistema a partir da data de nascimento; na correção vale o dia do primeiro envio.', 'NUMERICO', 'CANDIDATO',
                   'Conferir a validade da CIN do candidato, que depende da idade dele na data do envio.', NULL, NULL, 'CUMPRIMENTO_OBRIGACAO_LEGAL',
                   'Idade na data do envio', 'CALCULADO', 'INSCRICAO', '[]'::jsonb, true, NULL, NULL, NULL, NULL,
                   1, NULL, NULL, NULL, NULL, false, 0, NULL, 'PENDENTE', NULL, NULL
            WHERE NOT EXISTS (SELECT 1 FROM configuracao.dados_do_candidato WHERE codigo = 'IDADE_NA_DATA_DO_ENVIO');
            """);
        migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET semeado_pelo_sistema = true WHERE codigo IN ('CIN_TEM_DATA_DE_VALIDADE', 'IDADE_NA_DATA_DO_ENVIO');");
        migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET ativo = false WHERE codigo = 'CIN_VALIDADE_INDETERMINADA';");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET ativo = true WHERE codigo = 'CIN_VALIDADE_INDETERMINADA';");
    }
}
