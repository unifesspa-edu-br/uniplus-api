SELECT plataforma.garantir_gatilho('selecao.publicacoes_do_calculo', 'trg_publicacoes_do_calculo_somente_insercao',
    $definicao$CREATE TRIGGER trg_publicacoes_do_calculo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.publicacoes_do_calculo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.publicacoes_do_calculo', 'trg_publicacoes_do_calculo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_publicacoes_do_calculo_bloqueia_truncate BEFORE TRUNCATE ON selecao.publicacoes_do_calculo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
