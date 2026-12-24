SELECT plataforma.garantir_gatilho('selecao.formas_de_encaminhamento', 'trg_formas_de_encaminhamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_formas_de_encaminhamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.formas_de_encaminhamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.formas_de_encaminhamento', 'trg_formas_de_encaminhamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_formas_de_encaminhamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.formas_de_encaminhamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
