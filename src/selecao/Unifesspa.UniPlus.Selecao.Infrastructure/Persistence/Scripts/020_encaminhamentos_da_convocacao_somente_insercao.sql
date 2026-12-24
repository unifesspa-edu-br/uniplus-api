SELECT plataforma.garantir_gatilho('selecao.encaminhamentos_da_convocacao', 'trg_encaminhamentos_da_convocacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_encaminhamentos_da_convocacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.encaminhamentos_da_convocacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.encaminhamentos_da_convocacao', 'trg_encaminhamentos_da_convocacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_encaminhamentos_da_convocacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.encaminhamentos_da_convocacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
