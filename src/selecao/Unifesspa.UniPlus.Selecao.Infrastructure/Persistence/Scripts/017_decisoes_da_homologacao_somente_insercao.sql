SELECT plataforma.garantir_gatilho('selecao.decisoes_da_homologacao', 'trg_decisoes_da_homologacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_decisoes_da_homologacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.decisoes_da_homologacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_da_homologacao', 'trg_decisoes_da_homologacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_decisoes_da_homologacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.decisoes_da_homologacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
