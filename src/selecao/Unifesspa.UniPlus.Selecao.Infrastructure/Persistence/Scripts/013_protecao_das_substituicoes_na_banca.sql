SELECT plataforma.garantir_restricao('selecao.substituicoes_na_banca', 'ex_substituicoes_na_banca_periodo',
    $definicao$EXCLUDE USING gist (designacao_substituida_id WITH =, tstzrange(iniciada_em, encerrada_em) WITH &&)$definicao$);

SELECT plataforma.garantir_restricao('selecao.substituicoes_na_banca', 'ex_substituicoes_na_banca_substituta_periodo',
    $definicao$EXCLUDE USING gist (designacao_substituta_id WITH =, tstzrange(iniciada_em, encerrada_em) WITH &&)$definicao$);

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

SELECT plataforma.garantir_gatilho('selecao.substituicoes_na_banca', 'proteger_substituicao_na_banca',
    $definicao$CREATE TRIGGER proteger_substituicao_na_banca BEFORE INSERT OR DELETE OR UPDATE ON selecao.substituicoes_na_banca FOR EACH ROW EXECUTE FUNCTION selecao.proteger_substituicao_na_banca()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.substituicoes_na_banca', 'trg_substituicoes_na_banca_truncate',
    $definicao$CREATE TRIGGER trg_substituicoes_na_banca_truncate BEFORE TRUNCATE ON selecao.substituicoes_na_banca FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
