CREATE OR REPLACE FUNCTION selecao.fn_publicacoes_com_contexto_somente_insercao()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
    RAISE EXCEPTION 'O registro da publicação com contexto permite somente inclusão.'
        USING ERRCODE = '55006', TABLE = TG_TABLE_NAME, SCHEMA = TG_TABLE_SCHEMA;
END;
$$;

DROP TRIGGER IF EXISTS trg_publicacoes_com_contexto_somente_insercao ON selecao.publicacoes_com_contexto;
CREATE TRIGGER trg_publicacoes_com_contexto_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.publicacoes_com_contexto
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_publicacoes_com_contexto_somente_insercao();
DROP TRIGGER IF EXISTS trg_publicacoes_com_contexto_bloqueia_truncate ON selecao.publicacoes_com_contexto;
CREATE TRIGGER trg_publicacoes_com_contexto_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.publicacoes_com_contexto
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_publicacoes_com_contexto_somente_insercao();

DROP TRIGGER IF EXISTS trg_preliminares_do_definitivo_somente_insercao ON selecao.preliminares_do_definitivo;
CREATE TRIGGER trg_preliminares_do_definitivo_somente_insercao
    BEFORE UPDATE OR DELETE ON selecao.preliminares_do_definitivo
    FOR EACH ROW EXECUTE FUNCTION selecao.fn_publicacoes_com_contexto_somente_insercao();
DROP TRIGGER IF EXISTS trg_preliminares_do_definitivo_bloqueia_truncate ON selecao.preliminares_do_definitivo;
CREATE TRIGGER trg_preliminares_do_definitivo_bloqueia_truncate
    BEFORE TRUNCATE ON selecao.preliminares_do_definitivo
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_publicacoes_com_contexto_somente_insercao();
