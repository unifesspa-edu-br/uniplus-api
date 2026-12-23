DROP TRIGGER IF EXISTS trg_publicacoes_do_calculo_somente_insercao ON selecao.publicacoes_do_calculo;
CREATE TRIGGER trg_publicacoes_do_calculo_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.publicacoes_do_calculo
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_publicacoes_do_calculo_bloqueia_truncate ON selecao.publicacoes_do_calculo;
CREATE TRIGGER trg_publicacoes_do_calculo_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.publicacoes_do_calculo
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
