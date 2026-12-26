SELECT plataforma.garantir_gatilho('selecao.alteracoes_da_sessao', 'trg_alteracoes_da_sessao_somente_insercao',
    $definicao$CREATE TRIGGER trg_alteracoes_da_sessao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.alteracoes_da_sessao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.alteracoes_da_sessao', 'trg_alteracoes_da_sessao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_alteracoes_da_sessao_bloqueia_truncate BEFORE TRUNCATE ON selecao.alteracoes_da_sessao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.participantes_da_sessao', 'trg_participantes_da_sessao_somente_insercao',
    $definicao$CREATE TRIGGER trg_participantes_da_sessao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.participantes_da_sessao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.participantes_da_sessao', 'trg_participantes_da_sessao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_participantes_da_sessao_bloqueia_truncate BEFORE TRUNCATE ON selecao.participantes_da_sessao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.presencas_na_sessao', 'trg_presencas_na_sessao_somente_insercao',
    $definicao$CREATE TRIGGER trg_presencas_na_sessao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.presencas_na_sessao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.presencas_na_sessao', 'trg_presencas_na_sessao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_presencas_na_sessao_bloqueia_truncate BEFORE TRUNCATE ON selecao.presencas_na_sessao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
