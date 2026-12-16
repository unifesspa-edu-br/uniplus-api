-- O executor aplica o script inteiro numa transação; as travas preservam a cópia até a instalação das restrições.
LOCK TABLE selecao.bancas, selecao.bancas_requeridas, selecao.bancas_da_etapa IN SHARE ROW EXCLUSIVE MODE;

DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM selecao.bancas_requeridas f JOIN selecao.bancas_da_etapa e ON e.id = f.id) THEN
        RAISE EXCEPTION USING ERRCODE = '23505', MESSAGE = 'Há bancas de fase e etapa com o mesmo identificador; resolva a colisão antes de prosseguir.';
    END IF;
    IF EXISTS (SELECT 1 FROM selecao.bancas_requeridas f JOIN selecao.bancas_da_etapa e
               ON e.processo_seletivo_id = f.processo_seletivo_id AND e.chave_local = f.chave_local) THEN
        RAISE EXCEPTION USING ERRCODE = '23505', MESSAGE = 'Há bancas de fase e etapa com a mesma chave local no processo; resolva a colisão antes de prosseguir.';
    END IF;
END $$;

WITH declaracoes AS (
    SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas
    UNION ALL
    SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa
)
INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar)
SELECT id, processo_seletivo_id, chave_local, lugar FROM declaracoes
ON CONFLICT (id) DO NOTHING;

DO $$
BEGIN
    IF EXISTS (
        WITH declaracoes AS (
            SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_requeridas
            UNION ALL
            SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas_da_etapa
        )
        (SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas WHERE retirada_na_versao IS NULL EXCEPT SELECT * FROM declaracoes)
        UNION ALL
        (SELECT * FROM declaracoes EXCEPT SELECT id, processo_seletivo_id, chave_local, lugar FROM selecao.bancas WHERE retirada_na_versao IS NULL)
    ) THEN
        RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'As identidades e as declarações das bancas divergem; corrija os dados antes de prosseguir.';
    END IF;
END $$;

-- Recriar as FKs garante que sejam adiadas, permitindo gravar ou remover identidade e declaração em qualquer ordem.
ALTER TABLE selecao.bancas_requeridas DROP CONSTRAINT IF EXISTS fk_bancas_requeridas_banca;
ALTER TABLE selecao.bancas_requeridas ADD CONSTRAINT fk_bancas_requeridas_banca
    FOREIGN KEY (id, processo_seletivo_id, lugar) REFERENCES selecao.bancas (id, processo_seletivo_id, lugar)
    ON DELETE NO ACTION DEFERRABLE INITIALLY DEFERRED;
ALTER TABLE selecao.bancas_da_etapa DROP CONSTRAINT IF EXISTS fk_bancas_da_etapa_banca;
ALTER TABLE selecao.bancas_da_etapa ADD CONSTRAINT fk_bancas_da_etapa_banca
    FOREIGN KEY (id, processo_seletivo_id, lugar) REFERENCES selecao.bancas (id, processo_seletivo_id, lugar)
    ON DELETE NO ACTION DEFERRABLE INITIALLY DEFERRED;

-- A conferência no fim da transação também alcança remoções e mudanças de identificador.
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

        IF (identidade.id IS NULL AND total <> 0)
            OR (identidade.retirada_na_versao IS NOT NULL AND total <> 0)
            OR (identidade.retirada_na_versao IS NULL AND identidade.id IS NOT NULL AND (total <> 1 OR correspondentes <> 1)) THEN
            RAISE EXCEPTION USING ERRCODE = '23514',
                MESSAGE = format('A banca %s não possui exatamente uma declaração correspondente, ou tem declaração sem identidade; ajuste a identidade e a declaração na mesma transação.', banca_id);
        END IF;
    END LOOP;
    RETURN NULL;
END $$;

DROP TRIGGER IF EXISTS trg_bancas_uma_declaracao ON selecao.bancas;
CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local, lugar, retirada_na_versao ON selecao.bancas
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao();
DROP TRIGGER IF EXISTS trg_bancas_uma_declaracao ON selecao.bancas_requeridas;
CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local ON selecao.bancas_requeridas
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao();
DROP TRIGGER IF EXISTS trg_bancas_uma_declaracao ON selecao.bancas_da_etapa;
CREATE CONSTRAINT TRIGGER trg_bancas_uma_declaracao AFTER INSERT OR DELETE OR UPDATE OF id, processo_seletivo_id, chave_local ON selecao.bancas_da_etapa
    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_banca_com_uma_declaracao();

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
