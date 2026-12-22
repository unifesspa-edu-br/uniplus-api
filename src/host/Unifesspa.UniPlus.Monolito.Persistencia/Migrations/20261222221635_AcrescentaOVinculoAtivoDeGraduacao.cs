using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Unifesspa.UniPlus.Monolito.Persistencia.Migrations;

public partial class AcrescentaOVinculoAtivoDeGraduacao : Migration
{
    // O dado é localizado pelo código: o administrador pode tê-lo cadastrado antes, com outro identificador (ADR-0170).
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM configuracao.dados_do_candidato
                    WHERE codigo = 'VINCULO_ATIVO_GRADUACAO_UNIFESSPA'
                      AND ROW(tipo, origem, quantidade_de_valores, fonte_das_opcoes, formato, escopo,
                              fase_de_disponibilidade, fonte_do_valor, classificacao_protecao, finalidade_tratamento, hipotese_legal)
                          IS DISTINCT FROM ROW('SIM_OU_NAO', 'INTEGRACAO', 'VALOR_UNICO', NULL::text, NULL::text, 'CANDIDATO',
                              'HABILITACAO', 'INTEGRACAO:VINCULO_ATIVO_GRADUACAO_UNIFESSPA', 'PESSOAL',
                              'Verificar o vínculo ativo de graduação que o edital manda cancelar', 'CUMPRIMENTO_OBRIGACAO_LEGAL')) THEN
                    RAISE EXCEPTION 'O dado VINCULO_ATIVO_GRADUACAO_UNIFESSPA já existe no catálogo com outra definição. Preserve o cadastro existente, que pode já ser citado por processos, e dê outro código ao dado novo do sistema (ADR-0136).';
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
            SELECT 'fa700000-0000-7000-8000-000000000086'::uuid, true, 'INTEGRACAO:VINCULO_ATIVO_GRADUACAO_UNIFESSPA',
                   'VALOR_UNICO', 'PESSOAL', 'VINCULO_ATIVO_GRADUACAO_UNIFESSPA', NULL, '2026-01-01 00:00:00+00'::timestamptz,
                   NULL, 'Se a pessoa tem vínculo ativo de graduação na Unifesspa, segundo o SIGAA. Diz só sim ou não: não traz o curso nem o número de matrícula.',
                   'SIM_OU_NAO', 'CANDIDATO', 'Verificar o vínculo ativo de graduação que o edital manda cancelar', NULL, NULL,
                   'CUMPRIMENTO_OBRIGACAO_LEGAL', 'Vínculo ativo de graduação na Unifesspa', 'INTEGRACAO', 'HABILITACAO',
                   '[]'::jsonb, true, NULL, NULL, NULL, NULL, 1, NULL, NULL, NULL, NULL, false, 0, NULL, 'PENDENTE', NULL, NULL
            WHERE NOT EXISTS (SELECT 1 FROM configuracao.dados_do_candidato WHERE codigo = 'VINCULO_ATIVO_GRADUACAO_UNIFESSPA');
            """);
        migrationBuilder.Sql("UPDATE configuracao.dados_do_candidato SET semeado_pelo_sistema = true WHERE codigo = 'VINCULO_ATIVO_GRADUACAO_UNIFESSPA';");
    }

    // O dado não é apagado: um processo pode citá-lo, e o administrador pode tê-lo cadastrado antes desta migration.
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
