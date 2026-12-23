SELECT plataforma.garantir_gatilho('selecao.pareceres_da_classificacao', 'trg_pareceres_da_classificacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_pareceres_da_classificacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.pareceres_da_classificacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.pareceres_da_classificacao', 'trg_pareceres_da_classificacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_pareceres_da_classificacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.pareceres_da_classificacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_descumpridos_do_parecer', 'trg_itens_descumpridos_do_parecer_somente_insercao',
    $definicao$CREATE TRIGGER trg_itens_descumpridos_do_parecer_somente_insercao BEFORE DELETE OR UPDATE ON selecao.itens_descumpridos_do_parecer FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_descumpridos_do_parecer', 'trg_itens_descumpridos_do_parecer_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_itens_descumpridos_do_parecer_bloqueia_truncate BEFORE TRUNCATE ON selecao.itens_descumpridos_do_parecer FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
