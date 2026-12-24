SELECT plataforma.garantir_gatilho('selecao.votacoes_da_avaliacao', 'trg_votacoes_da_avaliacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_votacoes_da_avaliacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.votacoes_da_avaliacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.votacoes_da_avaliacao', 'trg_votacoes_da_avaliacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_votacoes_da_avaliacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.votacoes_da_avaliacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.integrantes_da_votacao', 'trg_integrantes_da_votacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_integrantes_da_votacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.integrantes_da_votacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.integrantes_da_votacao', 'trg_integrantes_da_votacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_integrantes_da_votacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.integrantes_da_votacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
