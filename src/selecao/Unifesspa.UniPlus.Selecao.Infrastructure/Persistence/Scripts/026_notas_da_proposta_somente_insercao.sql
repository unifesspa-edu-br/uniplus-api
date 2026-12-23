DROP TRIGGER IF EXISTS trg_notas_da_proposta_somente_insercao ON selecao.notas_da_proposta;
CREATE TRIGGER trg_notas_da_proposta_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.notas_da_proposta
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_notas_da_proposta_bloqueia_truncate ON selecao.notas_da_proposta;
CREATE TRIGGER trg_notas_da_proposta_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.notas_da_proposta
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
