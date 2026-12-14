ALTER TABLE selecao.substituicoes_na_banca DROP CONSTRAINT IF EXISTS ex_substituicoes_na_banca_periodo;
ALTER TABLE selecao.substituicoes_na_banca ADD CONSTRAINT ex_substituicoes_na_banca_periodo
    EXCLUDE USING gist (designacao_substituida_id WITH =, tstzrange(iniciada_em, encerrada_em) WITH &&);

ALTER TABLE selecao.substituicoes_na_banca DROP CONSTRAINT IF EXISTS ex_substituicoes_na_banca_substituta_periodo;
ALTER TABLE selecao.substituicoes_na_banca ADD CONSTRAINT ex_substituicoes_na_banca_substituta_periodo
    EXCLUDE USING gist (designacao_substituta_id WITH =, tstzrange(iniciada_em, encerrada_em) WITH &&);

CREATE OR REPLACE FUNCTION selecao.proteger_substituicao_na_banca() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF TG_OP = 'INSERT' THEN
        IF NEW.encerrada_em <= NEW.iniciada_em THEN
            RAISE EXCEPTION 'O fim da substituição deve ser posterior ao início na inserção.' USING ERRCODE = '23514';
        END IF;
        RETURN NEW;
    END IF;
    IF TG_OP = 'DELETE' THEN
        RAISE EXCEPTION 'Uma substituição não pode ser excluída.' USING ERRCODE = '23514';
    END IF;
    IF NEW.encerrada_em >= OLD.encerrada_em OR
        (NEW.id, NEW.banca_id, NEW.designacao_substituida_id, NEW.designacao_substituta_id,
         NEW.iniciada_em, NEW.registrada_em, NEW.motivo_cifrado, NEW.registrada_por_emissor, NEW.registrada_por_conta_id, NEW.created_at)
        IS DISTINCT FROM
        (OLD.id, OLD.banca_id, OLD.designacao_substituida_id, OLD.designacao_substituta_id,
         OLD.iniciada_em, OLD.registrada_em, OLD.motivo_cifrado, OLD.registrada_por_emissor, OLD.registrada_por_conta_id, OLD.created_at) THEN
        RAISE EXCEPTION 'A substituição só permite antecipar o fim.' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
END;
$$;

DROP TRIGGER IF EXISTS proteger_substituicao_na_banca ON selecao.substituicoes_na_banca;
CREATE TRIGGER proteger_substituicao_na_banca BEFORE INSERT OR UPDATE OR DELETE ON selecao.substituicoes_na_banca
    FOR EACH ROW EXECUTE FUNCTION selecao.proteger_substituicao_na_banca();

DROP TRIGGER IF EXISTS trg_substituicoes_na_banca_truncate ON selecao.substituicoes_na_banca;
CREATE TRIGGER trg_substituicoes_na_banca_truncate BEFORE TRUNCATE ON selecao.substituicoes_na_banca
    FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao();
