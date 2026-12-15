ALTER TABLE selecao.designacoes_na_banca DROP CONSTRAINT IF EXISTS ex_designacoes_na_banca_pessoa_vigencia;
ALTER TABLE selecao.designacoes_na_banca ADD CONSTRAINT ex_designacoes_na_banca_pessoa_vigencia
    EXCLUDE USING gist (banca_id WITH =, pessoa_emissor WITH =, pessoa_conta_id WITH =, tstzrange(vigente_de, vigente_ate) WITH &&)
    WHERE (designada_em IS NOT NULL AND revogada_em IS NULL);

ALTER TABLE selecao.designacoes_na_banca DROP CONSTRAINT IF EXISTS ex_designacoes_na_banca_presidencia_vigencia;
ALTER TABLE selecao.designacoes_na_banca ADD CONSTRAINT ex_designacoes_na_banca_presidencia_vigencia
    EXCLUDE USING gist (banca_id WITH =, tstzrange(vigente_de, vigente_ate) WITH &&)
    WHERE (designada_em IS NOT NULL AND revogada_em IS NULL AND funcao_na_banca = 'PRESIDENCIA');

ALTER TABLE selecao.designacoes_na_banca DROP CONSTRAINT IF EXISTS ex_designacoes_na_banca_vice_vigencia;
ALTER TABLE selecao.designacoes_na_banca ADD CONSTRAINT ex_designacoes_na_banca_vice_vigencia
    EXCLUDE USING gist (banca_id WITH =, tstzrange(vigente_de, vigente_ate) WITH &&)
    WHERE (designada_em IS NOT NULL AND revogada_em IS NULL AND funcao_na_banca = 'VICE_PRESIDENCIA');

CREATE INDEX IF NOT EXISTS ix_designacoes_na_banca_pessoa_vigente
    ON selecao.designacoes_na_banca (pessoa_emissor, pessoa_conta_id, banca_id)
    INCLUDE (vigente_de, vigente_ate) WHERE designada_em IS NOT NULL AND revogada_em IS NULL;

CREATE OR REPLACE FUNCTION selecao.proteger_designacao_na_banca() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'DELETE' THEN
        IF OLD.designada_em IS NOT NULL THEN
            RAISE EXCEPTION 'Uma designação registrada não pode ser excluída.' USING ERRCODE = '23514';
        END IF;
        RETURN OLD;
    END IF;
    IF OLD.designada_em IS NOT NULL AND
        (NEW.id, NEW.banca_id, NEW.portaria_id, NEW.pessoa_emissor, NEW.pessoa_conta_id, NEW.pessoa_nome,
         NEW.titularidade, NEW.funcao_na_banca, NEW.vigente_de, NEW.vigente_ate, NEW.designada_em, NEW.designada_por_emissor,
         NEW.designada_por_conta_id, NEW.versao_configuracao_id, NEW.created_at)
        IS DISTINCT FROM
        (OLD.id, OLD.banca_id, OLD.portaria_id, OLD.pessoa_emissor, OLD.pessoa_conta_id, OLD.pessoa_nome,
         OLD.titularidade, OLD.funcao_na_banca, OLD.vigente_de, OLD.vigente_ate, OLD.designada_em, OLD.designada_por_emissor,
         OLD.designada_por_conta_id, OLD.versao_configuracao_id, OLD.created_at) THEN
        RAISE EXCEPTION 'Os dados de uma designação registrada não podem ser alterados.' USING ERRCODE = '23514';
    END IF;
    IF OLD.revogada_em IS NOT NULL AND
        (NEW.revogada_em, NEW.revogada_por_emissor, NEW.revogada_por_conta_id) IS DISTINCT FROM
        (OLD.revogada_em, OLD.revogada_por_emissor, OLD.revogada_por_conta_id) THEN
        RAISE EXCEPTION 'A revogação de uma designação não pode ser alterada.' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS proteger_designacao_na_banca ON selecao.designacoes_na_banca;
CREATE TRIGGER proteger_designacao_na_banca BEFORE UPDATE OR DELETE ON selecao.designacoes_na_banca
    FOR EACH ROW EXECUTE FUNCTION selecao.proteger_designacao_na_banca();

DROP TRIGGER IF EXISTS trg_designacoes_na_banca_truncate ON selecao.designacoes_na_banca;
CREATE TRIGGER trg_designacoes_na_banca_truncate BEFORE TRUNCATE ON selecao.designacoes_na_banca
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
