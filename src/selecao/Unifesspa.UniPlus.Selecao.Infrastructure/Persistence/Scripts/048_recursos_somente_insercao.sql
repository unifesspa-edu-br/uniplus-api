SELECT plataforma.garantir_gatilho('selecao.recursos_apresentados', 'trg_recursos_apresentados_somente_insercao',
    $definicao$CREATE TRIGGER trg_recursos_apresentados_somente_insercao BEFORE DELETE OR UPDATE ON selecao.recursos_apresentados FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.recursos_apresentados', 'trg_recursos_apresentados_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_recursos_apresentados_bloqueia_truncate BEFORE TRUNCATE ON selecao.recursos_apresentados FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_recorridas', 'trg_decisoes_recorridas_somente_insercao',
    $definicao$CREATE TRIGGER trg_decisoes_recorridas_somente_insercao BEFORE DELETE OR UPDATE ON selecao.decisoes_recorridas FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_recorridas', 'trg_decisoes_recorridas_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_decisoes_recorridas_bloqueia_truncate BEFORE TRUNCATE ON selecao.decisoes_recorridas FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.versoes_do_recurso', 'trg_versoes_do_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_versoes_do_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.versoes_do_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.versoes_do_recurso', 'trg_versoes_do_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_versoes_do_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.versoes_do_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
