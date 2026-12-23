CREATE OR REPLACE FUNCTION selecao.fn_proteger_historico_da_inscricao()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'A tabela % é protegida contra esta operação.', TG_TABLE_NAME
        USING ERRCODE = 'check_violation', TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.historicos_das_respostas', 'trg_historicos_das_respostas_protecao',
    $definicao$CREATE TRIGGER trg_historicos_das_respostas_protecao BEFORE DELETE OR UPDATE ON selecao.historicos_das_respostas FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.historicos_das_respostas', 'trg_historicos_das_respostas_truncate',
    $definicao$CREATE TRIGGER trg_historicos_das_respostas_truncate BEFORE TRUNCATE ON selecao.historicos_das_respostas FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.historicos_dos_documentos', 'trg_historicos_dos_documentos_protecao',
    $definicao$CREATE TRIGGER trg_historicos_dos_documentos_protecao BEFORE DELETE OR UPDATE ON selecao.historicos_dos_documentos FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.historicos_dos_documentos', 'trg_historicos_dos_documentos_truncate',
    $definicao$CREATE TRIGGER trg_historicos_dos_documentos_truncate BEFORE TRUNCATE ON selecao.historicos_dos_documentos FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
