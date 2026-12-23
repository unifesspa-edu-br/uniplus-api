SELECT plataforma.garantir_gatilho('selecao.confirmacoes_das_notas_do_enem', 'trg_confirmacoes_das_notas_do_enem_somente_insercao',
    $definicao$CREATE TRIGGER trg_confirmacoes_das_notas_do_enem_somente_insercao BEFORE DELETE OR UPDATE ON selecao.confirmacoes_das_notas_do_enem FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.confirmacoes_das_notas_do_enem', 'trg_confirmacoes_das_notas_do_enem_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_confirmacoes_das_notas_do_enem_bloqueia_truncate BEFORE TRUNCATE ON selecao.confirmacoes_das_notas_do_enem FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
