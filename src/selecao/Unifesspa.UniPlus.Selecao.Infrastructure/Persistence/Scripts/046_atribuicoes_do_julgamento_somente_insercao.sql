SELECT plataforma.garantir_gatilho('selecao.atribuicoes_do_julgamento', 'trg_atribuicoes_do_julgamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_atribuicoes_do_julgamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.atribuicoes_do_julgamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.atribuicoes_do_julgamento', 'trg_atribuicoes_do_julgamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_atribuicoes_do_julgamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.atribuicoes_do_julgamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
