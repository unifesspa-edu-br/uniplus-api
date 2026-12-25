using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class AcrescentaAIdadeNoEnvioDaHabilitacao : Migration
{
    // O dado é localizado pelo código: o administrador pode tê-lo cadastrado antes, com outro identificador (ADR-0170).
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM configuracao.dados_do_candidato
                    WHERE codigo = 'IDADE_NO_ENVIO_DA_HABILITACAO'
                      AND ROW(tipo, origem, quantidade_de_valores, fonte_das_opcoes, formato, escopo,
                              fase_de_disponibilidade, fonte_do_valor, classificacao_protecao, finalidade_tratamento, hipotese_legal)
                          IS DISTINCT FROM ROW('NUMERICO', 'CALCULADO', 'VALOR_UNICO', NULL::text, NULL::text, 'CANDIDATO',
                              'HABILITACAO', 'ATRIBUTO_CANDIDATO:IDADE_NO_ENVIO_DA_HABILITACAO', 'PESSOAL',
                              'Conferir os documentos exigidos por idade, como o título de eleitor, a quitação eleitoral e o documento militar.', 'CUMPRIMENTO_OBRIGACAO_LEGAL')) THEN
                    RAISE EXCEPTION 'O dado IDADE_NO_ENVIO_DA_HABILITACAO já existe no catálogo com outra definição. Preserve o cadastro existente, que pode já ser citado por processos, e dê outro código ao dado novo do sistema (ADR-0136).';
                END IF;
            END $$;
            """);
        migrationBuilder.Sql("""
            INSERT INTO configuracao.dados_do_candidato
                (id, ativo, fonte_do_valor, quantidade_de_valores, classificacao_protecao, codigo, componente_exibicao,
                 created_at, created_by, descricao, tipo, escopo, finalidade_tratamento, fonte_das_opcoes,
                 formato, hipotese_legal, nome, origem, fase_de_disponibilidade, regras_padrao, semeado_pelo_sistema,
                 updated_at, updated_by, protecao_aceita_em, protecao_aceita_por, protecao_ciclo, protecao_recomendada,
                 protecao_decidida_em, protecao_decidida_por, protecao_justificativa, protecao_manifestacao_desfavoravel,
                 protecao_manifestacoes_no_ciclo, protecao_manifestada_em, protecao_situacao, protecao_solicitada_em, protecao_solicitada_por)
            SELECT 'fa700000-0000-7000-8000-000000000087'::uuid, true, 'ATRIBUTO_CANDIDATO:IDADE_NO_ENVIO_DA_HABILITACAO',
                   'VALOR_UNICO', 'PESSOAL', 'IDADE_NO_ENVIO_DA_HABILITACAO', NULL, '2026-01-01 00:00:00+00'::timestamptz,
                   NULL, 'Idade em anos completos do candidato no dia do primeiro envio aceito do formulário da habilitação de cada convocação, no fuso institucional, calculada pelo sistema a partir da data de nascimento. Até o envio, vale o dia da leitura; nos envios seguintes, vale o dia do primeiro envio.',
                   'NUMERICO', 'CANDIDATO', 'Conferir os documentos exigidos por idade, como o título de eleitor, a quitação eleitoral e o documento militar.', NULL, NULL,
                   'CUMPRIMENTO_OBRIGACAO_LEGAL', 'Idade no envio da habilitação', 'CALCULADO', 'HABILITACAO',
                   '[]'::jsonb, true, NULL, NULL, NULL, NULL, 1, NULL, NULL, NULL, NULL, false, 0, NULL, 'PENDENTE', NULL, NULL
            WHERE NOT EXISTS (SELECT 1 FROM configuracao.dados_do_candidato WHERE codigo = 'IDADE_NO_ENVIO_DA_HABILITACAO');
            """);
        migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET semeado_pelo_sistema = true WHERE codigo = 'IDADE_NO_ENVIO_DA_HABILITACAO';");
    }

    // O dado não é apagado: um processo pode citá-lo, e o administrador pode tê-lo cadastrado antes desta migration.
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
