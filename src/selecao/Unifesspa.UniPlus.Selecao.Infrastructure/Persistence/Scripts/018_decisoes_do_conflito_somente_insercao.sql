SELECT plataforma.garantir_gatilho('selecao.linhas_do_conflito_do_retorno', 'trg_linhas_do_conflito_do_retorno_somente_insercao',
    $definicao$CREATE TRIGGER trg_linhas_do_conflito_do_retorno_somente_insercao BEFORE DELETE OR UPDATE ON selecao.linhas_do_conflito_do_retorno FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.linhas_do_conflito_do_retorno', 'trg_linhas_do_conflito_do_retorno_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_linhas_do_conflito_do_retorno_bloqueia_truncate BEFORE TRUNCATE ON selecao.linhas_do_conflito_do_retorno FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.avaliacoes_do_conflito', 'trg_avaliacoes_do_conflito_somente_insercao',
    $definicao$CREATE TRIGGER trg_avaliacoes_do_conflito_somente_insercao BEFORE DELETE OR UPDATE ON selecao.avaliacoes_do_conflito FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.avaliacoes_do_conflito', 'trg_avaliacoes_do_conflito_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_avaliacoes_do_conflito_bloqueia_truncate BEFORE TRUNCATE ON selecao.avaliacoes_do_conflito FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.notas_da_linha_do_conflito', 'trg_notas_da_linha_do_conflito_somente_insercao',
    $definicao$CREATE TRIGGER trg_notas_da_linha_do_conflito_somente_insercao BEFORE DELETE OR UPDATE ON selecao.notas_da_linha_do_conflito FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.notas_da_linha_do_conflito', 'trg_notas_da_linha_do_conflito_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_notas_da_linha_do_conflito_bloqueia_truncate BEFORE TRUNCATE ON selecao.notas_da_linha_do_conflito FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_do_conflito_do_inep', 'trg_decisoes_do_conflito_do_inep_somente_insercao',
    $definicao$CREATE TRIGGER trg_decisoes_do_conflito_do_inep_somente_insercao BEFORE DELETE OR UPDATE ON selecao.decisoes_do_conflito_do_inep FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_do_conflito_do_inep', 'trg_decisoes_do_conflito_do_inep_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_decisoes_do_conflito_do_inep_bloqueia_truncate BEFORE TRUNCATE ON selecao.decisoes_do_conflito_do_inep FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
