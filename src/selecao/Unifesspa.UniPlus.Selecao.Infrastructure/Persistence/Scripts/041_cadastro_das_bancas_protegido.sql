-- Dois períodos de trabalho da mesma banca não coincidem nem em parte, mesmo em chamadas diferentes. A conferência fica para o fim
-- da transação: trocar os períodos inclui os novos e apaga os antigos em qualquer ordem.
SELECT plataforma.garantir_restricao('selecao.periodos_de_trabalho_da_banca', 'ex_periodos_de_trabalho_da_banca_periodo',
    $definicao$EXCLUDE USING gist (banca_id WITH =, tstzrange(inicia_em, termina_em) WITH &&) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_gatilho('selecao.parametros_da_entrevista', 'trg_parametros_da_entrevista_somente_insercao',
    $definicao$CREATE TRIGGER trg_parametros_da_entrevista_somente_insercao BEFORE DELETE OR UPDATE ON selecao.parametros_da_entrevista FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.parametros_da_entrevista', 'trg_parametros_da_entrevista_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_parametros_da_entrevista_bloqueia_truncate BEFORE TRUNCATE ON selecao.parametros_da_entrevista FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.alteracoes_da_banca', 'trg_alteracoes_da_banca_somente_insercao',
    $definicao$CREATE TRIGGER trg_alteracoes_da_banca_somente_insercao BEFORE DELETE OR UPDATE ON selecao.alteracoes_da_banca FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.alteracoes_da_banca', 'trg_alteracoes_da_banca_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_alteracoes_da_banca_bloqueia_truncate BEFORE TRUNCATE ON selecao.alteracoes_da_banca FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- O cadastro da banca muda, mas não se apaga, e o encerramento gravado é definitivo.
CREATE OR REPLACE FUNCTION selecao.fn_proteger_cadastro_da_banca() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP <> 'UPDATE' THEN
        RAISE EXCEPTION 'O cadastro da banca não pode ser apagado.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_cadastros_das_bancas_nao_apaga';
    END IF;
    IF OLD.encerrada_em IS NOT NULL
        AND (NEW.encerrada_em, NEW.encerrada_por_emissor, NEW.encerrada_por_conta_id)
            IS DISTINCT FROM (OLD.encerrada_em, OLD.encerrada_por_emissor, OLD.encerrada_por_conta_id) THEN
        RAISE EXCEPTION 'O encerramento da banca não pode ser alterado.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_cadastros_das_bancas_encerramento_definitivo';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.cadastros_das_bancas', 'trg_cadastros_das_bancas_protegido',
    $definicao$CREATE TRIGGER trg_cadastros_das_bancas_protegido BEFORE DELETE OR UPDATE ON selecao.cadastros_das_bancas FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_cadastro_da_banca()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.cadastros_das_bancas', 'trg_cadastros_das_bancas_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_cadastros_das_bancas_bloqueia_truncate BEFORE TRUNCATE ON selecao.cadastros_das_bancas FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_cadastro_da_banca()$definicao$);
