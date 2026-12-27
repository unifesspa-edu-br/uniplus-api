SELECT plataforma.garantir_gatilho('selecao.avaliacoes_da_etapa', 'trg_avaliacoes_da_etapa_somente_insercao',
    $definicao$CREATE TRIGGER trg_avaliacoes_da_etapa_somente_insercao BEFORE DELETE OR UPDATE ON selecao.avaliacoes_da_etapa FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.avaliacoes_da_etapa', 'trg_avaliacoes_da_etapa_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_avaliacoes_da_etapa_bloqueia_truncate BEFORE TRUNCATE ON selecao.avaliacoes_da_etapa FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
