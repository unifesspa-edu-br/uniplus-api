DROP TRIGGER IF EXISTS trg_recursos_apresentados_somente_insercao ON selecao.recursos_apresentados;
CREATE TRIGGER trg_recursos_apresentados_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.recursos_apresentados
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_recursos_apresentados_bloqueia_truncate ON selecao.recursos_apresentados;
CREATE TRIGGER trg_recursos_apresentados_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.recursos_apresentados
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_recorridas_somente_insercao ON selecao.decisoes_recorridas;
CREATE TRIGGER trg_decisoes_recorridas_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.decisoes_recorridas
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_recorridas_bloqueia_truncate ON selecao.decisoes_recorridas;
CREATE TRIGGER trg_decisoes_recorridas_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.decisoes_recorridas
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_versoes_do_recurso_somente_insercao ON selecao.versoes_do_recurso;
CREATE TRIGGER trg_versoes_do_recurso_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.versoes_do_recurso
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_versoes_do_recurso_bloqueia_truncate ON selecao.versoes_do_recurso;
CREATE TRIGGER trg_versoes_do_recurso_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.versoes_do_recurso
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
