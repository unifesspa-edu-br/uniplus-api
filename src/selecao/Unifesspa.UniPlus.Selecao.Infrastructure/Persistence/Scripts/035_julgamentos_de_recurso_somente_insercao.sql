SELECT plataforma.garantir_gatilho('selecao.julgamentos_de_recurso', 'trg_julgamentos_de_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_julgamentos_de_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.julgamentos_de_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.julgamentos_de_recurso', 'trg_julgamentos_de_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_julgamentos_de_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.julgamentos_de_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.recursos_do_julgamento', 'trg_recursos_do_julgamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_recursos_do_julgamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.recursos_do_julgamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.recursos_do_julgamento', 'trg_recursos_do_julgamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_recursos_do_julgamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.recursos_do_julgamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.encaminhamentos_do_recurso', 'trg_encaminhamentos_do_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_encaminhamentos_do_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.encaminhamentos_do_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.encaminhamentos_do_recurso', 'trg_encaminhamentos_do_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_encaminhamentos_do_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.encaminhamentos_do_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.propostas_do_julgamento', 'trg_propostas_do_julgamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_propostas_do_julgamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.propostas_do_julgamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.propostas_do_julgamento', 'trg_propostas_do_julgamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_propostas_do_julgamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.propostas_do_julgamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.notas_da_proposta', 'trg_notas_da_proposta_somente_insercao',
    $definicao$CREATE TRIGGER trg_notas_da_proposta_somente_insercao BEFORE DELETE OR UPDATE ON selecao.notas_da_proposta FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.notas_da_proposta', 'trg_notas_da_proposta_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_notas_da_proposta_bloqueia_truncate BEFORE TRUNCATE ON selecao.notas_da_proposta FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.votos_do_julgamento', 'trg_votos_do_julgamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_votos_do_julgamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.votos_do_julgamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.votos_do_julgamento', 'trg_votos_do_julgamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_votos_do_julgamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.votos_do_julgamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.votacoes_do_julgamento', 'trg_votacoes_do_julgamento_somente_insercao',
    $definicao$CREATE TRIGGER trg_votacoes_do_julgamento_somente_insercao BEFORE DELETE OR UPDATE ON selecao.votacoes_do_julgamento FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.votacoes_do_julgamento', 'trg_votacoes_do_julgamento_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_votacoes_do_julgamento_bloqueia_truncate BEFORE TRUNCATE ON selecao.votacoes_do_julgamento FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.devolucoes_da_proposta', 'trg_devolucoes_da_proposta_somente_insercao',
    $definicao$CREATE TRIGGER trg_devolucoes_da_proposta_somente_insercao BEFORE DELETE OR UPDATE ON selecao.devolucoes_da_proposta FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.devolucoes_da_proposta', 'trg_devolucoes_da_proposta_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_devolucoes_da_proposta_bloqueia_truncate BEFORE TRUNCATE ON selecao.devolucoes_da_proposta FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_de_recurso', 'trg_decisoes_de_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_decisoes_de_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.decisoes_de_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.decisoes_de_recurso', 'trg_decisoes_de_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_decisoes_de_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.decisoes_de_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
