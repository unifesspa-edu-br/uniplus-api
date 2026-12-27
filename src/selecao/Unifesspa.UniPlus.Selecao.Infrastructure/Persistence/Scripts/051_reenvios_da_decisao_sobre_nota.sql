SELECT plataforma.garantir_gatilho('selecao.reenvios_da_decisao_sobre_nota', 'trg_reenvios_decisao_nota_somente_insercao',
    $definicao$CREATE TRIGGER trg_reenvios_decisao_nota_somente_insercao BEFORE DELETE OR UPDATE ON selecao.reenvios_da_decisao_sobre_nota FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.reenvios_da_decisao_sobre_nota', 'trg_reenvios_decisao_nota_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_reenvios_decisao_nota_bloqueia_truncate BEFORE TRUNCATE ON selecao.reenvios_da_decisao_sobre_nota FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
