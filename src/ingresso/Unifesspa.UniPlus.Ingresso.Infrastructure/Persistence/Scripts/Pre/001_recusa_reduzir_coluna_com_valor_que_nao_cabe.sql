DO $$
DECLARE
    alvo record;
    existe boolean;
BEGIN
    FOR alvo IN SELECT * FROM (VALUES
            ('ingresso', 'convocacoes', 'oferta_cidade_do_local', 150),
            ('ingresso', 'matriculas', 'oferta_cidade_do_local', 150)
        ) AS colunas(esquema, tabela, coluna, limite)
    LOOP
        IF to_regclass(format('%I.%I', alvo.esquema, alvo.tabela)) IS NOT NULL AND EXISTS (
            SELECT 1 FROM information_schema.columns
            WHERE table_schema = alvo.esquema AND table_name = alvo.tabela AND column_name = alvo.coluna
              AND data_type = 'character varying' AND character_maximum_length > alvo.limite
        ) THEN
            EXECUTE format('SELECT EXISTS (SELECT 1 FROM %I.%I WHERE length(%I) > %s)',
                alvo.esquema, alvo.tabela, alvo.coluna, alvo.limite) INTO existe;
            IF existe THEN
                RAISE EXCEPTION 'Implantação recusada: valor excede o limite de %.%.%.',
                    alvo.esquema, alvo.tabela, alvo.coluna;
            END IF;
        END IF;
    END LOOP;
END;
$$;
