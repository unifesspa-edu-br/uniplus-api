DROP TRIGGER IF EXISTS trg_decisoes_da_homologacao_somente_insercao ON selecao.decisoes_da_homologacao;
CREATE TRIGGER trg_decisoes_da_homologacao_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.decisoes_da_homologacao
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_da_homologacao_bloqueia_truncate ON selecao.decisoes_da_homologacao;
CREATE TRIGGER trg_decisoes_da_homologacao_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.decisoes_da_homologacao
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
