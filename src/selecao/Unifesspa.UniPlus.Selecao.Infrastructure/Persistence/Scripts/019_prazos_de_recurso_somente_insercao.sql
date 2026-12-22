DROP TRIGGER IF EXISTS trg_prazos_de_recurso_somente_insercao ON selecao.prazos_de_recurso;
CREATE TRIGGER trg_prazos_de_recurso_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.prazos_de_recurso
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_prazos_de_recurso_bloqueia_truncate ON selecao.prazos_de_recurso;
CREATE TRIGGER trg_prazos_de_recurso_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.prazos_de_recurso
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
