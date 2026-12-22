DROP TRIGGER IF EXISTS trg_prazos_manifestacao_interesse_somente_insercao ON selecao.prazos_manifestacao_interesse;
CREATE TRIGGER trg_prazos_manifestacao_interesse_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.prazos_manifestacao_interesse
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_prazos_manifestacao_interesse_bloqueia_truncate ON selecao.prazos_manifestacao_interesse;
CREATE TRIGGER trg_prazos_manifestacao_interesse_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.prazos_manifestacao_interesse
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_manifestacoes_de_interesse_somente_insercao ON selecao.manifestacoes_de_interesse;
CREATE TRIGGER trg_manifestacoes_de_interesse_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.manifestacoes_de_interesse
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_manifestacoes_de_interesse_bloqueia_truncate ON selecao.manifestacoes_de_interesse;
CREATE TRIGGER trg_manifestacoes_de_interesse_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.manifestacoes_de_interesse
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
