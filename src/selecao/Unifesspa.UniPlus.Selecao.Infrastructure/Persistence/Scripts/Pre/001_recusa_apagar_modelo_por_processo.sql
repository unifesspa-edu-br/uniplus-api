DO $$
DECLARE
    quantidade_de_modelos bigint := 0;
    quantidade_de_exigencias bigint := 0;
    condicao_de_modelo text;
BEGIN
    IF to_regclass('selecao.modelos_de_documento') IS NOT NULL THEN
        EXECUTE 'SELECT count(*) FROM selecao.modelos_de_documento' INTO quantidade_de_modelos;
    END IF;

    IF to_regclass('selecao.documentos_exigidos') IS NOT NULL THEN
        SELECT string_agg(format('%I IS NOT NULL', column_name), ' OR ')
        INTO condicao_de_modelo
        FROM information_schema.columns
        WHERE table_schema = 'selecao' AND table_name = 'documentos_exigidos'
          AND column_name IN ('modelo_id', 'modelo_nome_arquivo', 'modelo_formato', 'modelo_hash_sha256');

        IF condicao_de_modelo IS NOT NULL THEN
            EXECUTE 'SELECT count(*) FROM selecao.documentos_exigidos WHERE ' || condicao_de_modelo INTO quantidade_de_exigencias;
        END IF;
    END IF;

    IF quantidade_de_modelos > 0 OR quantidade_de_exigencias > 0 THEN
        RAISE EXCEPTION 'Implantação recusada: há % linha(s) de modelos por processo e % exigência(s) com modelo.',
            quantidade_de_modelos, quantidade_de_exigencias;
    END IF;
END;
$$;
