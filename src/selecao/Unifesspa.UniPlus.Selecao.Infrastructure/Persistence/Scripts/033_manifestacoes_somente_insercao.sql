SELECT plataforma.garantir_gatilho('selecao.prazos_manifestacao_interesse', 'trg_prazos_manifestacao_interesse_somente_insercao',
    $definicao$CREATE TRIGGER trg_prazos_manifestacao_interesse_somente_insercao BEFORE DELETE OR UPDATE ON selecao.prazos_manifestacao_interesse FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.prazos_manifestacao_interesse', 'trg_prazos_manifestacao_interesse_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_prazos_manifestacao_interesse_bloqueia_truncate BEFORE TRUNCATE ON selecao.prazos_manifestacao_interesse FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.manifestacoes_de_interesse', 'trg_manifestacoes_de_interesse_somente_insercao',
    $definicao$CREATE TRIGGER trg_manifestacoes_de_interesse_somente_insercao BEFORE DELETE OR UPDATE ON selecao.manifestacoes_de_interesse FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.manifestacoes_de_interesse', 'trg_manifestacoes_de_interesse_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_manifestacoes_de_interesse_bloqueia_truncate BEFORE TRUNCATE ON selecao.manifestacoes_de_interesse FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
