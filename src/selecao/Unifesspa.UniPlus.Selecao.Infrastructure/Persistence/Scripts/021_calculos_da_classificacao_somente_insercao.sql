SELECT plataforma.garantir_gatilho('selecao.calculos_da_classificacao', 'trg_calculos_da_classificacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_calculos_da_classificacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.calculos_da_classificacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.calculos_da_classificacao', 'trg_calculos_da_classificacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_calculos_da_classificacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.calculos_da_classificacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.ofertas_do_calculo', 'trg_ofertas_do_calculo_somente_insercao',
    $definicao$CREATE TRIGGER trg_ofertas_do_calculo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.ofertas_do_calculo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.ofertas_do_calculo', 'trg_ofertas_do_calculo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_ofertas_do_calculo_bloqueia_truncate BEFORE TRUNCATE ON selecao.ofertas_do_calculo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.vagas_da_oferta_no_calculo', 'trg_vagas_da_oferta_no_calculo_somente_insercao',
    $definicao$CREATE TRIGGER trg_vagas_da_oferta_no_calculo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.vagas_da_oferta_no_calculo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.vagas_da_oferta_no_calculo', 'trg_vagas_da_oferta_no_calculo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_vagas_da_oferta_no_calculo_bloqueia_truncate BEFORE TRUNCATE ON selecao.vagas_da_oferta_no_calculo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.participacoes_na_classificacao', 'trg_participacoes_na_classificacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_participacoes_na_classificacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.participacoes_na_classificacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.participacoes_na_classificacao', 'trg_participacoes_na_classificacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_participacoes_na_classificacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.participacoes_na_classificacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.edicoes_comparadas_na_nota', 'trg_edicoes_comparadas_na_nota_somente_insercao',
    $definicao$CREATE TRIGGER trg_edicoes_comparadas_na_nota_somente_insercao BEFORE DELETE OR UPDATE ON selecao.edicoes_comparadas_na_nota FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.edicoes_comparadas_na_nota', 'trg_edicoes_comparadas_na_nota_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_edicoes_comparadas_na_nota_bloqueia_truncate BEFORE TRUNCATE ON selecao.edicoes_comparadas_na_nota FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.eliminacoes_da_classificacao', 'trg_eliminacoes_da_classificacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_eliminacoes_da_classificacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.eliminacoes_da_classificacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.eliminacoes_da_classificacao', 'trg_eliminacoes_da_classificacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_eliminacoes_da_classificacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.eliminacoes_da_classificacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.classificados_nas_vagas', 'trg_classificados_nas_vagas_somente_insercao',
    $definicao$CREATE TRIGGER trg_classificados_nas_vagas_somente_insercao BEFORE DELETE OR UPDATE ON selecao.classificados_nas_vagas FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.classificados_nas_vagas', 'trg_classificados_nas_vagas_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_classificados_nas_vagas_bloqueia_truncate BEFORE TRUNCATE ON selecao.classificados_nas_vagas FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.colocacoes_na_lista_de_espera', 'trg_colocacoes_na_lista_de_espera_somente_insercao',
    $definicao$CREATE TRIGGER trg_colocacoes_na_lista_de_espera_somente_insercao BEFORE DELETE OR UPDATE ON selecao.colocacoes_na_lista_de_espera FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.colocacoes_na_lista_de_espera', 'trg_colocacoes_na_lista_de_espera_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_colocacoes_na_lista_de_espera_bloqueia_truncate BEFORE TRUNCATE ON selecao.colocacoes_na_lista_de_espera FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.inscricoes_no_calculo', 'trg_inscricoes_no_calculo_somente_insercao',
    $definicao$CREATE TRIGGER trg_inscricoes_no_calculo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.inscricoes_no_calculo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.inscricoes_no_calculo', 'trg_inscricoes_no_calculo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_inscricoes_no_calculo_bloqueia_truncate BEFORE TRUNCATE ON selecao.inscricoes_no_calculo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
