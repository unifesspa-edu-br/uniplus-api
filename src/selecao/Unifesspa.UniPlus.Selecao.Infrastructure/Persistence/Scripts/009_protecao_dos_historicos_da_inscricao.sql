CREATE OR REPLACE FUNCTION selecao.fn_proteger_historico_da_inscricao()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'A tabela % é protegida contra esta operação.', TG_TABLE_NAME
        USING ERRCODE = 'check_violation', TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
END;
$$;

DROP TRIGGER IF EXISTS trg_historicos_das_respostas_protecao ON selecao.historicos_das_respostas;
CREATE TRIGGER trg_historicos_das_respostas_protecao
    BEFORE UPDATE OR DELETE ON selecao.historicos_das_respostas
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_historicos_das_respostas_truncate ON selecao.historicos_das_respostas;
CREATE TRIGGER trg_historicos_das_respostas_truncate
    BEFORE TRUNCATE ON selecao.historicos_das_respostas
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();

DROP TRIGGER IF EXISTS trg_historicos_dos_documentos_protecao ON selecao.historicos_dos_documentos;
CREATE TRIGGER trg_historicos_dos_documentos_protecao
    BEFORE UPDATE OR DELETE ON selecao.historicos_dos_documentos
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
DROP TRIGGER IF EXISTS trg_historicos_dos_documentos_truncate ON selecao.historicos_dos_documentos;
CREATE TRIGGER trg_historicos_dos_documentos_truncate
    BEFORE TRUNCATE ON selecao.historicos_dos_documentos
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
