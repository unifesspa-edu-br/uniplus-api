SELECT plataforma.garantir_gatilho('selecao.lancamentos_de_nota', 'trg_lancamentos_de_nota_somente_insercao',
    $definicao$CREATE TRIGGER trg_lancamentos_de_nota_somente_insercao BEFORE DELETE OR UPDATE ON selecao.lancamentos_de_nota FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.lancamentos_de_nota', 'trg_lancamentos_de_nota_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_lancamentos_de_nota_bloqueia_truncate BEFORE TRUNCATE ON selecao.lancamentos_de_nota FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.origens_importacao_nota', 'trg_origens_importacao_nota_somente_insercao',
    $definicao$CREATE TRIGGER trg_origens_importacao_nota_somente_insercao BEFORE DELETE OR UPDATE ON selecao.origens_importacao_nota FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.origens_importacao_nota', 'trg_origens_importacao_nota_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_origens_importacao_nota_bloqueia_truncate BEFORE TRUNCATE ON selecao.origens_importacao_nota FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

CREATE OR REPLACE FUNCTION selecao.fn_conferir_origem_da_nota() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM selecao.origens_importacao_nota
        WHERE lancamento_id = NEW.id AND tipo_de_origem = NEW.tipo_de_origem
          AND inscricao_id = NEW.inscricao_id AND etapa_processo_id = NEW.etapa_processo_id
          AND item_codigo = NEW.item_codigo
    ) THEN
        RAISE EXCEPTION USING ERRCODE = '23514', MESSAGE = 'O lançamento de nota deve ter uma origem correspondente.';
    END IF;
    RETURN NULL;
END $$;

-- A versão anterior não grava após a conversão e a nova só grava após este script.
SELECT plataforma.garantir_gatilho('selecao.lancamentos_de_nota', 'trg_lancamento_exige_origem',
    $definicao$CREATE CONSTRAINT TRIGGER trg_lancamento_exige_origem AFTER INSERT ON selecao.lancamentos_de_nota DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.fn_conferir_origem_da_nota()$definicao$);
