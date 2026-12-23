CREATE OR REPLACE FUNCTION selecao.fn_marco_de_apresentacao_do_arquivo()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    IF OLD.apresentado_em IS NOT NULL AND NEW.apresentado_em IS DISTINCT FROM OLD.apresentado_em THEN
        RAISE EXCEPTION 'A data de apresentação do arquivo não pode ser alterada.'
            USING ERRCODE = 'check_violation', CONSTRAINT = TG_ARGV[0],
                  TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
    END IF;
    RETURN NEW;
END;
$$;

CREATE OR REPLACE FUNCTION selecao.fn_retencao_do_arquivo_apresentado()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM selecao.inscricoes WHERE id = OLD.inscricao_id) THEN
        RAISE EXCEPTION 'O arquivo apresentado deve ser guardado enquanto existir a inscrição.'
            USING ERRCODE = 'check_violation', CONSTRAINT = TG_ARGV[0],
                  TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
    END IF;
    RETURN OLD;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.arquivos_da_apresentacao', 'trg_arquivos_da_apresentacao_marco_de_apresentacao',
    $definicao$CREATE TRIGGER trg_arquivos_da_apresentacao_marco_de_apresentacao BEFORE UPDATE ON selecao.arquivos_da_apresentacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_marco_de_apresentacao_do_arquivo('ck_arquivos_da_apresentacao_marco')$definicao$);

SELECT plataforma.garantir_gatilho('selecao.arquivos_da_apresentacao', 'trg_arquivos_da_apresentacao_retencao_do_apresentado',
    $definicao$CREATE TRIGGER trg_arquivos_da_apresentacao_retencao_do_apresentado BEFORE DELETE ON selecao.arquivos_da_apresentacao FOR EACH ROW WHEN ((old.apresentado_em IS NOT NULL)) EXECUTE FUNCTION selecao.fn_retencao_do_arquivo_apresentado('ck_arquivos_da_apresentacao_retencao')$definicao$);
