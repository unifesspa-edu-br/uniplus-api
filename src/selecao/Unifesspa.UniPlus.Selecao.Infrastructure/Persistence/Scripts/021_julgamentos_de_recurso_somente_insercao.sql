DROP TRIGGER IF EXISTS trg_julgamentos_de_recurso_somente_insercao ON selecao.julgamentos_de_recurso;
CREATE TRIGGER trg_julgamentos_de_recurso_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.julgamentos_de_recurso
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_julgamentos_de_recurso_bloqueia_truncate ON selecao.julgamentos_de_recurso;
CREATE TRIGGER trg_julgamentos_de_recurso_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.julgamentos_de_recurso
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_recursos_do_julgamento_somente_insercao ON selecao.recursos_do_julgamento;
CREATE TRIGGER trg_recursos_do_julgamento_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.recursos_do_julgamento
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_recursos_do_julgamento_bloqueia_truncate ON selecao.recursos_do_julgamento;
CREATE TRIGGER trg_recursos_do_julgamento_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.recursos_do_julgamento
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_encaminhamentos_do_recurso_somente_insercao ON selecao.encaminhamentos_do_recurso;
CREATE TRIGGER trg_encaminhamentos_do_recurso_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.encaminhamentos_do_recurso
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_encaminhamentos_do_recurso_bloqueia_truncate ON selecao.encaminhamentos_do_recurso;
CREATE TRIGGER trg_encaminhamentos_do_recurso_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.encaminhamentos_do_recurso
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_propostas_do_julgamento_somente_insercao ON selecao.propostas_do_julgamento;
CREATE TRIGGER trg_propostas_do_julgamento_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.propostas_do_julgamento
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_propostas_do_julgamento_bloqueia_truncate ON selecao.propostas_do_julgamento;
CREATE TRIGGER trg_propostas_do_julgamento_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.propostas_do_julgamento
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_votos_do_julgamento_somente_insercao ON selecao.votos_do_julgamento;
CREATE TRIGGER trg_votos_do_julgamento_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.votos_do_julgamento
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_votos_do_julgamento_bloqueia_truncate ON selecao.votos_do_julgamento;
CREATE TRIGGER trg_votos_do_julgamento_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.votos_do_julgamento
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_votacoes_do_julgamento_somente_insercao ON selecao.votacoes_do_julgamento;
CREATE TRIGGER trg_votacoes_do_julgamento_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.votacoes_do_julgamento
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_votacoes_do_julgamento_bloqueia_truncate ON selecao.votacoes_do_julgamento;
CREATE TRIGGER trg_votacoes_do_julgamento_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.votacoes_do_julgamento
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_devolucoes_da_proposta_somente_insercao ON selecao.devolucoes_da_proposta;
CREATE TRIGGER trg_devolucoes_da_proposta_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.devolucoes_da_proposta
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_devolucoes_da_proposta_bloqueia_truncate ON selecao.devolucoes_da_proposta;
CREATE TRIGGER trg_devolucoes_da_proposta_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.devolucoes_da_proposta
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_de_recurso_somente_insercao ON selecao.decisoes_de_recurso;
CREATE TRIGGER trg_decisoes_de_recurso_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.decisoes_de_recurso
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_de_recurso_bloqueia_truncate ON selecao.decisoes_de_recurso;
CREATE TRIGGER trg_decisoes_de_recurso_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.decisoes_de_recurso
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
