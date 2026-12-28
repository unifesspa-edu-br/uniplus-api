SELECT plataforma.garantir_restricao('selecao.pessoas_da_portaria', 'uq_pessoas_da_portaria_conta',
    'UNIQUE (portaria_id, pessoa_emissor, pessoa_conta_id)');

SELECT plataforma.garantir_indice('selecao.pessoas_da_portaria', 'ix_pessoas_da_portaria_conta',
    $definicao$CREATE INDEX ix_pessoas_da_portaria_conta ON selecao.pessoas_da_portaria USING btree (processo_seletivo_id, pessoa_emissor, pessoa_conta_id)$definicao$);

SELECT plataforma.garantir_restricao('selecao.termos_assinados_da_banca', 'uq_termos_banca_pessoa',
    'UNIQUE (id, processo_seletivo_id, pessoa_emissor, pessoa_conta_id)');

-- Adiadas para o fim da transação: o termo recebe a conta na mesma gravação em que a pessoa entra na portaria.
SELECT plataforma.garantir_restricao('selecao.pessoas_da_portaria', 'fk_pessoas_da_portaria_termo',
    $definicao$FOREIGN KEY (termo_id, processo_seletivo_id, pessoa_emissor, pessoa_conta_id) REFERENCES selecao.termos_assinados_da_banca(id, processo_seletivo_id, pessoa_emissor, pessoa_conta_id) DEFERRABLE INITIALLY DEFERRED$definicao$);

-- A designação sem portaria (em montagem, gravada antes da portaria com pessoas) não é conferida pela chave.
SELECT plataforma.garantir_restricao('selecao.designacoes_na_banca', 'fk_designacoes_pessoa_portaria',
    $definicao$FOREIGN KEY (portaria_id, pessoa_emissor, pessoa_conta_id) REFERENCES selecao.pessoas_da_portaria(portaria_id, pessoa_emissor, pessoa_conta_id)$definicao$);

CREATE OR REPLACE FUNCTION selecao.conferir_pessoa_da_portaria_na_designacao() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE
    registrando boolean;
    pessoa record;
BEGIN
    registrando := NEW.designada_em IS NOT NULL AND (TG_OP = 'INSERT' OR OLD.designada_em IS NULL);
    IF TG_OP = 'UPDATE' AND NOT registrando THEN
        RETURN NEW;
    END IF;
    IF NEW.portaria_id IS NULL THEN
        IF registrando THEN
            RAISE EXCEPTION 'A designação registrada exige a portaria.' USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_com_portaria';
        END IF;
        RETURN NEW;
    END IF;
    PERFORM 1 FROM selecao.portarias_de_designacao WHERE id = NEW.portaria_id FOR SHARE;
    SELECT retirada_em, termo_id INTO pessoa FROM selecao.pessoas_da_portaria
        WHERE portaria_id = NEW.portaria_id AND pessoa_emissor = NEW.pessoa_emissor AND pessoa_conta_id = NEW.pessoa_conta_id
        FOR SHARE;
    IF pessoa.retirada_em IS NOT NULL THEN
        RAISE EXCEPTION 'A pessoa foi retirada da portaria.' USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_pessoa_retirada';
    END IF;
    IF registrando AND NOT EXISTS (SELECT 1 FROM selecao.termos_assinados_da_banca WHERE id = pessoa.termo_id AND situacao = 'VERIFICADO') THEN
        RAISE EXCEPTION 'A designação exige o termo verificado.' USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_termo_verificado';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.designacoes_na_banca', 'conferir_pessoa_da_portaria_na_designacao',
    $definicao$CREATE TRIGGER conferir_pessoa_da_portaria_na_designacao BEFORE INSERT OR UPDATE ON selecao.designacoes_na_banca FOR EACH ROW EXECUTE FUNCTION selecao.conferir_pessoa_da_portaria_na_designacao()$definicao$);

CREATE OR REPLACE FUNCTION selecao.proteger_portaria_de_designacao() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.processo_seletivo_id <> OLD.processo_seletivo_id THEN
        RAISE EXCEPTION 'O processo da portaria não muda.' USING ERRCODE = '23514';
    END IF;
    IF (NEW.numero <> OLD.numero OR (OLD.data_da_portaria IS NOT NULL AND NEW.data_da_portaria IS DISTINCT FROM OLD.data_da_portaria))
        AND EXISTS (SELECT 1 FROM selecao.designacoes_na_banca WHERE portaria_id = OLD.id AND designada_em IS NOT NULL) THEN
        RAISE EXCEPTION 'O número e a data não mudam depois que uma banca é confirmada com a portaria.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_portaria_numero_e_data_fixos';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.portarias_de_designacao', 'proteger_portaria_de_designacao',
    $definicao$CREATE TRIGGER proteger_portaria_de_designacao BEFORE UPDATE ON selecao.portarias_de_designacao FOR EACH ROW EXECUTE FUNCTION selecao.proteger_portaria_de_designacao()$definicao$);

CREATE OR REPLACE FUNCTION selecao.proteger_pessoa_da_portaria() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF (NEW.portaria_id, NEW.processo_seletivo_id, NEW.pessoa_emissor, NEW.pessoa_conta_id)
        IS DISTINCT FROM (OLD.portaria_id, OLD.processo_seletivo_id, OLD.pessoa_emissor, OLD.pessoa_conta_id) THEN
        RAISE EXCEPTION 'A portaria e a conta da pessoa não mudam.' USING ERRCODE = '23514';
    END IF;
    -- A banca encerrada não prende a pessoa na portaria.
    IF OLD.retirada_em IS NULL AND NEW.retirada_em IS NOT NULL AND EXISTS (
        SELECT 1 FROM selecao.designacoes_na_banca d JOIN selecao.bancas b ON b.id = d.banca_id
        WHERE d.portaria_id = OLD.portaria_id AND d.pessoa_emissor = OLD.pessoa_emissor AND d.pessoa_conta_id = OLD.pessoa_conta_id
          AND d.revogada_em IS NULL AND (d.vigente_ate IS NULL OR d.vigente_ate > now()) AND b.retirada_na_versao IS NULL
          AND NOT EXISTS (SELECT 1 FROM selecao.cadastros_das_bancas c WHERE c.id = b.id AND c.encerrada_em IS NOT NULL)) THEN
        RAISE EXCEPTION 'A pessoa está em banca e não pode ser retirada da portaria.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_pessoa_da_portaria_em_banca';
    END IF;
    -- Quem foi retirado e volta à portaria entra com o termo desta nova inclusão.
    IF OLD.retirada_em IS NULL AND OLD.termo_id IS NOT NULL AND NEW.termo_id IS DISTINCT FROM OLD.termo_id AND EXISTS (
        SELECT 1 FROM selecao.designacoes_na_banca WHERE portaria_id = OLD.portaria_id
          AND pessoa_emissor = OLD.pessoa_emissor AND pessoa_conta_id = OLD.pessoa_conta_id AND designada_em IS NOT NULL) THEN
        RAISE EXCEPTION 'O termo não muda depois de designação confirmada.' USING ERRCODE = '23514';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.pessoas_da_portaria', 'proteger_pessoa_da_portaria',
    $definicao$CREATE TRIGGER proteger_pessoa_da_portaria BEFORE UPDATE ON selecao.pessoas_da_portaria FOR EACH ROW EXECUTE FUNCTION selecao.proteger_pessoa_da_portaria()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.pessoas_da_portaria', 'trg_pessoas_da_portaria_truncate',
    $definicao$CREATE TRIGGER trg_pessoas_da_portaria_truncate BEFORE TRUNCATE ON selecao.pessoas_da_portaria FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

CREATE OR REPLACE FUNCTION selecao.proteger_termo_verificado() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    IF OLD.situacao = 'VERIFICADO' THEN
        RAISE EXCEPTION 'O termo verificado não muda.' USING ERRCODE = '23514', CONSTRAINT = 'ck_termo_verificado_nao_muda';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.termos_assinados_da_banca', 'proteger_termo_verificado',
    $definicao$CREATE TRIGGER proteger_termo_verificado BEFORE UPDATE ON selecao.termos_assinados_da_banca FOR EACH ROW EXECUTE FUNCTION selecao.proteger_termo_verificado()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.termos_assinados_da_banca', 'trg_termos_assinados_da_banca_truncate',
    $definicao$CREATE TRIGGER trg_termos_assinados_da_banca_truncate BEFORE TRUNCATE ON selecao.termos_assinados_da_banca FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
