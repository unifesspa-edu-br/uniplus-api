SELECT plataforma.garantir_restricao('selecao.julgamentos_do_definitivo', 'fk_julgamentos_do_definitivo_publicacao',
    $definicao$FOREIGN KEY (ato_id, processo_seletivo_id, chamada_id, papel) REFERENCES selecao.publicacoes_com_contexto(ato_id, processo_seletivo_id, chamada_id, papel_do_item) ON DELETE RESTRICT DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_gatilho('selecao.julgamentos_do_definitivo', 'trg_julgamentos_do_definitivo_somente_insercao',
    $definicao$CREATE TRIGGER trg_julgamentos_do_definitivo_somente_insercao BEFORE DELETE OR UPDATE ON selecao.julgamentos_do_definitivo FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.julgamentos_do_definitivo', 'trg_julgamentos_do_definitivo_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_julgamentos_do_definitivo_bloqueia_truncate BEFORE TRUNCATE ON selecao.julgamentos_do_definitivo FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- A decisão e o registro do definitivo podem ser gravados na mesma transação.
CREATE OR REPLACE FUNCTION selecao.verificar_julgamento_do_definitivo() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM selecao.julgamentos_de_recurso julgamento
        JOIN selecao.decisoes_de_recurso decisao ON decisao.julgamento_id = julgamento.id
        WHERE julgamento.id = NEW.julgamento_id AND julgamento.chamada_id IS NOT DISTINCT FROM NEW.chamada_id) THEN
        RAISE EXCEPTION 'O julgamento deve ter decisão e pertencer à mesma chamada do resultado definitivo.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_julgamentos_do_definitivo_decisao_chamada';
    END IF;
    IF NEW.chamada_id IS NULL AND NOT EXISTS (
        SELECT 1 FROM selecao.atos_do_processo ato
        WHERE ato.id = NEW.ato_id AND ato.processo_seletivo_id = NEW.processo_seletivo_id
            AND split_part(ato.item_do_edital, '|', 3) = 'DEFINITIVO') THEN
        RAISE EXCEPTION 'O ato deve ser uma publicação de resultado definitivo do mesmo processo.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_julgamentos_do_definitivo_ato_sem_chamada';
    END IF;
    RETURN NULL;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.julgamentos_do_definitivo', 'verificar_julgamento_do_definitivo',
    $definicao$CREATE CONSTRAINT TRIGGER verificar_julgamento_do_definitivo AFTER INSERT ON selecao.julgamentos_do_definitivo DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.verificar_julgamento_do_definitivo()$definicao$);
