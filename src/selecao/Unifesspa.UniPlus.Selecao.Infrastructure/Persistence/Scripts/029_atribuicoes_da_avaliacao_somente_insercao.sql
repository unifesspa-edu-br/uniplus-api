SELECT plataforma.garantir_gatilho('selecao.atribuicoes_da_avaliacao', 'trg_atribuicoes_da_avaliacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_atribuicoes_da_avaliacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.atribuicoes_da_avaliacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.atribuicoes_da_avaliacao', 'trg_atribuicoes_da_avaliacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_atribuicoes_da_avaliacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.atribuicoes_da_avaliacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
