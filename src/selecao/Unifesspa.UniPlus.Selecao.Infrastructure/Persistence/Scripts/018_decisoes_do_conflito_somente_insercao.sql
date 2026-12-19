DROP TRIGGER IF EXISTS trg_linhas_do_conflito_do_retorno_somente_insercao ON selecao.linhas_do_conflito_do_retorno;
CREATE TRIGGER trg_linhas_do_conflito_do_retorno_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.linhas_do_conflito_do_retorno
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_linhas_do_conflito_do_retorno_bloqueia_truncate ON selecao.linhas_do_conflito_do_retorno;
CREATE TRIGGER trg_linhas_do_conflito_do_retorno_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.linhas_do_conflito_do_retorno
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_avaliacoes_do_conflito_somente_insercao ON selecao.avaliacoes_do_conflito;
CREATE TRIGGER trg_avaliacoes_do_conflito_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.avaliacoes_do_conflito
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_avaliacoes_do_conflito_bloqueia_truncate ON selecao.avaliacoes_do_conflito;
CREATE TRIGGER trg_avaliacoes_do_conflito_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.avaliacoes_do_conflito
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_notas_da_linha_do_conflito_somente_insercao ON selecao.notas_da_linha_do_conflito;
CREATE TRIGGER trg_notas_da_linha_do_conflito_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.notas_da_linha_do_conflito
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_notas_da_linha_do_conflito_bloqueia_truncate ON selecao.notas_da_linha_do_conflito;
CREATE TRIGGER trg_notas_da_linha_do_conflito_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.notas_da_linha_do_conflito
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_do_conflito_do_inep_somente_insercao ON selecao.decisoes_do_conflito_do_inep;
CREATE TRIGGER trg_decisoes_do_conflito_do_inep_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.decisoes_do_conflito_do_inep
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_decisoes_do_conflito_do_inep_bloqueia_truncate ON selecao.decisoes_do_conflito_do_inep;
CREATE TRIGGER trg_decisoes_do_conflito_do_inep_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.decisoes_do_conflito_do_inep
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
