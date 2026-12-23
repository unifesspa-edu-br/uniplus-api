-- Impede desconfirmar um documento confirmado, mudar seu processo ou truncar a tabela.
-- Documentos citados por atos permanecem protegidos pelas chaves estrangeiras.
CREATE OR REPLACE FUNCTION selecao.fn_retencao_do_documento_confirmado()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION
        'Operação não permitida pela regra de retenção de documentos confirmados.'
        USING ERRCODE = 'check_violation',
              CONSTRAINT = TG_ARGV[0],
              TABLE = TG_TABLE_NAME,
              SCHEMA = TG_TABLE_SCHEMA;
END;
$$;

DROP TRIGGER IF EXISTS trg_documentos_a_publicar_retencao_delete ON selecao.documentos_a_publicar;

SELECT plataforma.garantir_gatilho('selecao.documentos_a_publicar', 'trg_documentos_a_publicar_retencao_update',
    $definicao$CREATE TRIGGER trg_documentos_a_publicar_retencao_update BEFORE UPDATE ON selecao.documentos_a_publicar FOR EACH ROW WHEN ((((old.situacao)::text = 'CONFIRMADO'::text) AND (((new.situacao)::text IS DISTINCT FROM 'CONFIRMADO'::text) OR (new.processo_seletivo_id IS DISTINCT FROM old.processo_seletivo_id)))) EXECUTE FUNCTION selecao.fn_retencao_do_documento_confirmado('ck_documentos_a_publicar_confirmado_retido')$definicao$);

SELECT plataforma.garantir_gatilho('selecao.documentos_a_publicar', 'trg_documentos_a_publicar_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_documentos_a_publicar_bloqueia_truncate BEFORE TRUNCATE ON selecao.documentos_a_publicar FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_retencao_do_documento_confirmado('ck_documentos_a_publicar_confirmado_retido')$definicao$);
