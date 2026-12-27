-- O documento do resultado muda da geração para a situação em que ela termina, só nas colunas que registram como terminou, e o pronto
-- ainda passa a substituído quando outra emissão da mesma lista é pedida.
CREATE OR REPLACE FUNCTION selecao.fn_termino_do_documento_do_resultado()
RETURNS trigger
LANGUAGE plpgsql
AS $$
DECLARE
    colunas_do_termino CONSTANT text[] := ARRAY['situacao', 'falha', 'gerado_em', 'updated_at'];
    colunas_da_substituicao CONSTANT text[] := ARRAY['situacao', 'updated_at'];
BEGIN
    IF OLD.situacao = 'EM_GERACAO' AND NEW.situacao IN ('PRONTO', 'FALHOU', 'DESCARTADO')
        AND to_jsonb(NEW) - colunas_do_termino = to_jsonb(OLD) - colunas_do_termino THEN
        RETURN NEW;
    END IF;
    IF OLD.situacao = 'PRONTO' AND NEW.situacao = 'SUBSTITUIDO'
        AND to_jsonb(NEW) - colunas_da_substituicao = to_jsonb(OLD) - colunas_da_substituicao THEN
        RETURN NEW;
    END IF;
    RAISE EXCEPTION 'O documento do resultado só muda ao terminar a geração ou ao ser substituído.'
        USING ERRCODE = 'check_violation', TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.documentos_do_resultado', 'trg_documentos_do_resultado_termino',
    $definicao$CREATE TRIGGER trg_documentos_do_resultado_termino BEFORE UPDATE ON selecao.documentos_do_resultado FOR EACH ROW EXECUTE FUNCTION selecao.fn_termino_do_documento_do_resultado()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.documentos_do_resultado', 'trg_documentos_do_resultado_bloqueia_delete',
    $definicao$CREATE TRIGGER trg_documentos_do_resultado_bloqueia_delete BEFORE DELETE ON selecao.documentos_do_resultado FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.documentos_do_resultado', 'trg_documentos_do_resultado_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_documentos_do_resultado_bloqueia_truncate BEFORE TRUNCATE ON selecao.documentos_do_resultado FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);


SELECT plataforma.garantir_gatilho('selecao.arquivos_do_resultado', 'trg_arquivos_do_resultado_somente_insercao',
    $definicao$CREATE TRIGGER trg_arquivos_do_resultado_somente_insercao BEFORE DELETE OR UPDATE ON selecao.arquivos_do_resultado FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.arquivos_do_resultado', 'trg_arquivos_do_resultado_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_arquivos_do_resultado_bloqueia_truncate BEFORE TRUNCATE ON selecao.arquivos_do_resultado FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.assinantes_do_resultado', 'trg_assinantes_do_resultado_somente_insercao',
    $definicao$CREATE TRIGGER trg_assinantes_do_resultado_somente_insercao BEFORE DELETE OR UPDATE ON selecao.assinantes_do_resultado FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.assinantes_do_resultado', 'trg_assinantes_do_resultado_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_assinantes_do_resultado_bloqueia_truncate BEFORE TRUNCATE ON selecao.assinantes_do_resultado FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
