DO $$
DECLARE
    alvo record;
    existe boolean;
BEGIN
    FOR alvo IN SELECT * FROM (VALUES
            ('selecao', 'recursos_ofertados', 'recurso_nome', 200),
            ('selecao', 'historicos_dos_documentos', 'tipo_documento_codigo', 50),
            ('selecao', 'documentos_exigidos', 'tipo_documento_codigo', 50),
            ('selecao', 'documentos_exigidos', 'tipo_documento_categoria', 50),
            ('selecao', 'deficiencias_atendidas', 'tipo_deficiencia_nome', 200),
            ('selecao', 'dados_dos_formularios', 'classificacao_protecao', 20),
            ('selecao', 'configuracoes_de_vagas', 'oferta_cidade_do_local', 150),
            ('selecao', 'condicoes_ofertadas', 'condicao_nome', 200),
            ('selecao', 'apresentacoes_de_documento', 'tipo_documento_codigo', 50)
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

    FOR alvo IN SELECT * FROM (VALUES
            ('selecao', 'areas_do_quadro_de_pesos', 'peso', 'peso <> round(peso, 2) OR peso >= 100'),
            ('selecao', 'areas_do_quadro_de_pesos', 'corte', 'corte <> round(corte, 3)')
        ) AS colunas(esquema, tabela, coluna, condicao)
    LOOP
        IF to_regclass(format('%I.%I', alvo.esquema, alvo.tabela)) IS NOT NULL AND EXISTS (
            SELECT 1 FROM information_schema.columns
            WHERE table_schema = alvo.esquema AND table_name = alvo.tabela AND column_name = alvo.coluna
              AND data_type = 'numeric' AND numeric_scale = 4
        ) THEN
            EXECUTE format('SELECT EXISTS (SELECT 1 FROM %I.%I WHERE %s)',
                alvo.esquema, alvo.tabela, alvo.condicao) INTO existe;
            IF existe THEN
                RAISE EXCEPTION 'Implantação recusada: valor perderia precisão em %.%.%.',
                    alvo.esquema, alvo.tabela, alvo.coluna;
            END IF;
        END IF;
    END LOOP;
END;
$$;
