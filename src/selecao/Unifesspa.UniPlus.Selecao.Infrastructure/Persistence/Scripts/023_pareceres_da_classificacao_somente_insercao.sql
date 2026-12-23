DROP TRIGGER IF EXISTS trg_pareceres_da_classificacao_somente_insercao ON selecao.pareceres_da_classificacao;
CREATE TRIGGER trg_pareceres_da_classificacao_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.pareceres_da_classificacao
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_pareceres_da_classificacao_bloqueia_truncate ON selecao.pareceres_da_classificacao;
CREATE TRIGGER trg_pareceres_da_classificacao_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.pareceres_da_classificacao
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_itens_descumpridos_do_parecer_somente_insercao ON selecao.itens_descumpridos_do_parecer;
CREATE TRIGGER trg_itens_descumpridos_do_parecer_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.itens_descumpridos_do_parecer
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_itens_descumpridos_do_parecer_bloqueia_truncate ON selecao.itens_descumpridos_do_parecer;
CREATE TRIGGER trg_itens_descumpridos_do_parecer_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.itens_descumpridos_do_parecer
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
