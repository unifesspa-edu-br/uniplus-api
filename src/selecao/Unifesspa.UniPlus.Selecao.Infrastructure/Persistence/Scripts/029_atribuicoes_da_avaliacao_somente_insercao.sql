DROP TRIGGER IF EXISTS trg_atribuicoes_da_avaliacao_somente_insercao ON selecao.atribuicoes_da_avaliacao;
CREATE TRIGGER trg_atribuicoes_da_avaliacao_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.atribuicoes_da_avaliacao
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_atribuicoes_da_avaliacao_bloqueia_truncate ON selecao.atribuicoes_da_avaliacao;
CREATE TRIGGER trg_atribuicoes_da_avaliacao_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.atribuicoes_da_avaliacao
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
