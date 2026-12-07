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

DROP TRIGGER IF EXISTS trg_documentos_a_publicar_retencao_update ON selecao.documentos_a_publicar;
CREATE TRIGGER trg_documentos_a_publicar_retencao_update
    BEFORE UPDATE ON selecao.documentos_a_publicar
    FOR EACH ROW
    WHEN (OLD.situacao = 'CONFIRMADO' AND (NEW.situacao IS DISTINCT FROM 'CONFIRMADO' OR NEW.processo_seletivo_id IS DISTINCT FROM OLD.processo_seletivo_id))
    EXECUTE FUNCTION selecao.fn_retencao_do_documento_confirmado('ck_documentos_a_publicar_confirmado_retido');

DROP TRIGGER IF EXISTS trg_documentos_a_publicar_bloqueia_truncate ON selecao.documentos_a_publicar;
CREATE TRIGGER trg_documentos_a_publicar_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.documentos_a_publicar
    FOR EACH STATEMENT
    EXECUTE FUNCTION selecao.fn_retencao_do_documento_confirmado('ck_documentos_a_publicar_confirmado_retido');
