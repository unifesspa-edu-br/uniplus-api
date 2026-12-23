CREATE OR REPLACE FUNCTION selecao.verificar_banca_nao_retirada_para_designacao() RETURNS trigger
LANGUAGE plpgsql AS $$
DECLARE
    versao_da_retirada integer;
BEGIN
    SELECT retirada_na_versao INTO versao_da_retirada FROM selecao.bancas WHERE id = NEW.banca_id FOR SHARE;
    IF versao_da_retirada IS NOT NULL THEN
        RAISE EXCEPTION 'Não é possível inserir designação em banca retirada.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_designacao_banca_nao_retirada';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.designacoes_na_banca', 'verificar_banca_nao_retirada_para_designacao',
    $definicao$CREATE TRIGGER verificar_banca_nao_retirada_para_designacao BEFORE INSERT ON selecao.designacoes_na_banca FOR EACH ROW EXECUTE FUNCTION selecao.verificar_banca_nao_retirada_para_designacao()$definicao$);
