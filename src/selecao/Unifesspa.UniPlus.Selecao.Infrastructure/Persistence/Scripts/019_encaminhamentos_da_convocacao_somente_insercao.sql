DROP TRIGGER IF EXISTS trg_encaminhamentos_da_convocacao_somente_insercao ON selecao.encaminhamentos_da_convocacao;
CREATE TRIGGER trg_encaminhamentos_da_convocacao_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.encaminhamentos_da_convocacao
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_encaminhamentos_da_convocacao_bloqueia_truncate ON selecao.encaminhamentos_da_convocacao;
CREATE TRIGGER trg_encaminhamentos_da_convocacao_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.encaminhamentos_da_convocacao
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
