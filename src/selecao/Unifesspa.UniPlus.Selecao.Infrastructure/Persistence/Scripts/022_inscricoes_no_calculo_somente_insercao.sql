DROP TRIGGER IF EXISTS trg_inscricoes_no_calculo_somente_insercao ON selecao.inscricoes_no_calculo;
CREATE TRIGGER trg_inscricoes_no_calculo_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.inscricoes_no_calculo
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_inscricoes_no_calculo_bloqueia_truncate ON selecao.inscricoes_no_calculo;
CREATE TRIGGER trg_inscricoes_no_calculo_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.inscricoes_no_calculo
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
