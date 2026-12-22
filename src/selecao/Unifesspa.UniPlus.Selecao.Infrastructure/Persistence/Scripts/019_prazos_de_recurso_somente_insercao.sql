SELECT plataforma.garantir_gatilho('selecao.prazos_de_recurso', 'trg_prazos_de_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_prazos_de_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.prazos_de_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.prazos_de_recurso', 'trg_prazos_de_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_prazos_de_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.prazos_de_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
