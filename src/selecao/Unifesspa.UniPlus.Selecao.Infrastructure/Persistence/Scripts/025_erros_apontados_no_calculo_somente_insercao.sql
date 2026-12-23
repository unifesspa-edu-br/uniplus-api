SELECT plataforma.garantir_gatilho('selecao.erros_apontados_no_calculo', 'trg_erros_apontados_no_calculo_somente_insercao',
    $definicao$CREATE TRIGGER trg_erros_apontados_no_calculo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.erros_apontados_no_calculo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.erros_apontados_no_calculo', 'trg_erros_apontados_no_calculo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_erros_apontados_no_calculo_bloqueia_truncate BEFORE TRUNCATE ON selecao.erros_apontados_no_calculo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
