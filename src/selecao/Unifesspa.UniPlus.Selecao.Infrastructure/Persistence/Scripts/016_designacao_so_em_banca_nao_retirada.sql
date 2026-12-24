-- Recusa a designação em banca retirada do edital ou encerrada pela unidade, na inclusão e no registro. O encerramento se lê depois
-- de travar a banca, em outro comando: só assim se vê o que foi confirmado enquanto a trava era esperada.
CREATE OR REPLACE FUNCTION selecao.verificar_banca_nao_retirada_para_designacao() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    versao_da_retirada integer;
    instante_do_encerramento timestamptz;
BEGIN
    SELECT retirada_na_versao INTO versao_da_retirada FROM selecao.bancas WHERE id = NEW.banca_id FOR SHARE;
    IF versao_da_retirada IS NOT NULL THEN
        RAISE EXCEPTION 'Não é possível inserir designação em banca retirada.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_banca_nao_retirada';
    END IF;
    SELECT encerrada_em INTO instante_do_encerramento FROM selecao.cadastros_das_bancas WHERE id = NEW.banca_id;
    IF instante_do_encerramento IS NOT NULL THEN
        RAISE EXCEPTION 'Não é possível designar integrante em banca encerrada.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_banca_nao_encerrada';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.designacoes_na_banca', 'verificar_banca_nao_retirada_para_designacao',
    $definicao$CREATE TRIGGER verificar_banca_nao_retirada_para_designacao BEFORE INSERT OR UPDATE OF designada_em ON selecao.designacoes_na_banca FOR EACH ROW EXECUTE FUNCTION selecao.verificar_banca_nao_retirada_para_designacao()$definicao$);
