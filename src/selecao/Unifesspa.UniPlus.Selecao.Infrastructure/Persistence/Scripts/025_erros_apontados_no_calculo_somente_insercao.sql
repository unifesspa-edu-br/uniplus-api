DROP TRIGGER IF EXISTS trg_erros_apontados_no_calculo_somente_insercao ON selecao.erros_apontados_no_calculo;
CREATE TRIGGER trg_erros_apontados_no_calculo_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.erros_apontados_no_calculo
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_erros_apontados_no_calculo_bloqueia_truncate ON selecao.erros_apontados_no_calculo;
CREATE TRIGGER trg_erros_apontados_no_calculo_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.erros_apontados_no_calculo
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
