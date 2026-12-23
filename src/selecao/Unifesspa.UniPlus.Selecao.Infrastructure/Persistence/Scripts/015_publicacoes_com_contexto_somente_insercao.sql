SELECT plataforma.garantir_gatilho('selecao.publicacoes_com_contexto', 'trg_publicacoes_com_contexto_somente_insercao',
    $definicao$CREATE TRIGGER trg_publicacoes_com_contexto_somente_insercao BEFORE DELETE OR UPDATE ON selecao.publicacoes_com_contexto FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.publicacoes_com_contexto', 'trg_publicacoes_com_contexto_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_publicacoes_com_contexto_bloqueia_truncate BEFORE TRUNCATE ON selecao.publicacoes_com_contexto FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.preliminares_do_definitivo', 'trg_preliminares_do_definitivo_somente_insercao',
    $definicao$CREATE TRIGGER trg_preliminares_do_definitivo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.preliminares_do_definitivo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.preliminares_do_definitivo', 'trg_preliminares_do_definitivo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_preliminares_do_definitivo_bloqueia_truncate BEFORE TRUNCATE ON selecao.preliminares_do_definitivo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
