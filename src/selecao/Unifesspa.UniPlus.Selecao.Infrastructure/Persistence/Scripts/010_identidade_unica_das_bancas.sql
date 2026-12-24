-- As declarações de fase e de etapa não podem repetir o identificador nem a chave local da banca no processo.
CREATE OR REPLACE FUNCTION selecao.conferir_colisoes_das_bancas() RETURNS void
LANGUAGE plpgsql AS $$
BEGIN
    IF EXISTS (SELECT 1 FROM selecao.bancas_requeridas f JOIN selecao.bancas_da_etapa e ON e.id = f.id) THEN
        RAISE EXCEPTION USING ERRCODE = '23505', MESSAGE = 'Há bancas de fase e etapa com o mesmo identificador; resolva a colisão antes de prosseguir.';
    END IF;
    IF EXISTS (SELECT 1 FROM selecao.bancas_requeridas f JOIN selecao.bancas_da_etapa e
               ON e.processo_seletivo_id = f.processo_seletivo_id AND e.chave_local = f.chave_local) THEN
        RAISE EXCEPTION USING ERRCODE = '23505', MESSAGE = 'Há bancas de fase e etapa com a mesma chave local no processo; resolva a colisão antes de prosseguir.';
    END IF;
END $$;

SELECT selecao.conferir_colisoes_das_bancas();

-- As três tabelas só são travadas quando há o que copiar ou falta uma das restrições: com todas instaladas, são elas que
-- mantêm cada declaração com a sua identidade. A trava preserva a cópia até a instalação das restrições, na mesma transação.
DO $$
DECLARE
    v_objetos integer;
BEGIN
    SELECT (SELECT count(*) FROM pg_constraint
            WHERE (conrelid, conname) IN (('selecao.bancas_requeridas'::regclass, 'fk_bancas_requeridas_banca'),
                                          ('selecao.bancas_da_etapa'::regclass, 'fk_bancas_da_etapa_banca')))
         + (SELECT count(*) FROM pg_trigger
            WHERE tgname = 'trg_bancas_uma_declaracao'
              AND tgrelid IN ('selecao.bancas'::regclass, 'selecao.bancas_requeridas'::regclass, 'selecao.bancas_da_etapa'::regclass))
    INTO v_objetos;
    IF v_objetos = 5
        AND NOT EXISTS (SELECT id FROM selecao.bancas_requeridas UNION ALL SELECT id FROM selecao.bancas_da_etapa
                        EXCEPT SELECT id FROM selecao.bancas) THEN
        RETURN;
    END IF;

    LOCK TABLE selecao.bancas, selecao.bancas_requeridas, selecao.bancas_da_etapa IN SHARE ROW EXCLUSIVE MODE;
    PERFORM selecao.conferir_colisoes_das_bancas();
    INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar)
    SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas
    UNION ALL
    SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa
    ON CONFLICT (id) DO NOTHING;
    -- Confere já a cópia: com conferência adiada pendente, o banco não deixa alterar as restrições destas tabelas.
    SET CONSTRAINTS ALL IMMEDIATE;
END $$;

-- A banca do edital tem exatamente uma declaração. A que a unidade cadastra não tem nenhuma, e a origem dela é uma banca do edital.
CREATE OR REPLACE FUNCTION selecao.fn_banca_com_uma_declaracao() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    ids uuid[];
    banca_id uuid;
    identidade selecao.bancas%ROWTYPE;
    total integer;
    correspondentes integer;
BEGIN
    IF TG_OP = 'INSERT' THEN
        ids := ARRAY[NEW.id];
    ELSIF TG_OP = 'DELETE' THEN
        ids := ARRAY[OLD.id];
    ELSE
        ids := ARRAY[OLD.id, NEW.id];
    END IF;

    FOR banca_id IN SELECT DISTINCT unnest(ids) ORDER BY 1 LOOP
        SELECT * INTO identidade FROM selecao.bancas WHERE id = banca_id FOR SHARE;
        PERFORM 1 FROM selecao.bancas_requeridas WHERE id = banca_id FOR SHARE;
        PERFORM 1 FROM selecao.bancas_da_etapa WHERE id = banca_id FOR SHARE;

        WITH declaracoes AS (
            SELECT processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas WHERE id = banca_id
            UNION ALL
            SELECT processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa WHERE id = banca_id
        )
        SELECT count(*), count(*) FILTER (WHERE d.processo_seletivo_id = identidade.processo_seletivo_id
            AND d.chave_local = identidade.chave_local AND d.lugar = identidade.lugar)
        INTO total, correspondentes
        FROM declaracoes d;

        IF identidade.banca_de_origem_id IS NOT NULL THEN
            IF total <> 0 OR EXISTS (SELECT 1 FROM selecao.bancas o
                                     WHERE o.id = identidade.banca_de_origem_id AND o.banca_de_origem_id IS NOT NULL) THEN
                RAISE EXCEPTION USING ERRCODE = '23514',
                    MESSAGE = format('A banca %s, cadastrada pela unidade, tem declaração ou não tem como origem uma banca do edital.', banca_id);
            END IF;
            CONTINUE;
        END IF;

        IF (identidade.id IS NULL AND total <> 0)
            OR (identidade.retirada_na_versao IS NOT NULL AND total <> 0)
            OR (identidade.retirada_na_versao IS NULL AND identidade.id IS NOT NULL AND (total <> 1 OR correspondentes <> 1)) THEN
            RAISE EXCEPTION USING ERRCODE = '23514',
                MESSAGE = format('A banca %s não possui exatamente uma declaração correspondente, ou tem declaração sem identidade; ajuste a identidade e a declaração na mesma transação.', banca_id);
        END IF;
    END LOOP;
    RETURN NULL;
END $$;

-- As chaves e os gatilhos são adiados: permitem gravar ou remover identidade e declaração em qualquer ordem, e a conferência
-- no fim da transação também alcança remoções e mudanças de identificador.
SELECT plataforma.garantir_restricao('selecao.bancas_requeridas', 'fk_bancas_requeridas_banca',
    $definicao$FOREIGN KEY (id, processo_seletivo_id, lugar) REFERENCES selecao.bancas(id, processo_seletivo_id, lugar) DEFERRABLE INITIALLY DEFERRED$definicao$);
SELECT plataforma.garantir_restricao('selecao.bancas_da_etapa', 'fk_bancas_da_etapa_banca',
    $definicao$FOREIGN KEY (id, processo_seletivo_id, lugar) REFERENCES selecao.bancas(id, processo_seletivo_id, lugar) DEFERRABLE INITIALLY DEFERRED$definicao$);
SELECT plataforma.garantir_gatilho('selecao.bancas', 'trg_bancas_uma_declaracao',
    $definicao$CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local, lugar, retirada_na_versao, banca_de_origem_id ON selecao.bancas DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.bancas_requeridas', 'trg_bancas_uma_declaracao',
    $definicao$CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local ON selecao.bancas_requeridas DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.bancas_da_etapa', 'trg_bancas_uma_declaracao',
    $definicao$CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local ON selecao.bancas_da_etapa DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao()$definicao$);

-- Roda em toda subida e depois das restrições: dado divergente gravado enquanto elas faltavam impede a implantação.
DO $$
BEGIN
    IF EXISTS (
        WITH declaracoes AS (
            SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas
            UNION ALL
            SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa
        )
        (SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas
            WHERE retirada_na_versao IS NULL AND banca_de_origem_id IS NULL EXCEPT SELECT * FROM declaracoes)
        UNION ALL
        (SELECT * FROM declaracoes EXCEPT SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas
            WHERE retirada_na_versao IS NULL AND banca_de_origem_id IS NULL)
    ) THEN
        RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'As identidades e as declarações das bancas divergem; corrija os dados antes de prosseguir.';
    END IF;
END $$;

-- Confere a unicidade no processo inteiro após a migration remover os índices anteriores.
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_index WHERE indexrelid = to_regclass('selecao.ux_bancas_processo_chave_local')
                   AND indrelid = 'selecao.bancas'::regclass AND indisunique AND indisvalid
                   AND indpred IS NULL AND indexprs IS NULL AND indnkeyatts = 2 AND indnatts = 2
                   AND indkey[0] = (SELECT attnum FROM pg_attribute WHERE attrelid = 'selecao.bancas'::regclass AND attname = 'processo_seletivo_id')
                   AND indkey[1] = (SELECT attnum FROM pg_attribute WHERE attrelid = 'selecao.bancas'::regclass AND attname = 'chave_local')) THEN
        RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'O índice único das identidades das bancas não está disponível; aplique a estrutura correta antes de prosseguir.';
    END IF;
END $$;
