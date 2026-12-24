SELECT plataforma.garantir_gatilho('selecao.resultados_das_avaliacoes', 'trg_resultados_das_avaliacoes_somente_insercao',
    $definicao$CREATE TRIGGER trg_resultados_das_avaliacoes_somente_insercao BEFORE DELETE OR UPDATE ON selecao.resultados_das_avaliacoes FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.resultados_das_avaliacoes', 'trg_resultados_das_avaliacoes_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_resultados_das_avaliacoes_bloqueia_truncate BEFORE TRUNCATE ON selecao.resultados_das_avaliacoes FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- A conferência fica para o fim da transação porque o ato e os resultados se gravam juntos, em qualquer ordem. As publicações com
-- contexto são sempre originais: a errata e a retificação não têm linha lá e por isso são recusadas.
CREATE OR REPLACE FUNCTION selecao.verificar_publicacao_do_resultado() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM selecao.publicacoes_com_contexto publicacao
        JOIN selecao.avaliacoes_da_convocacao avaliacao ON avaliacao.id = NEW.avaliacao_id
        JOIN selecao.encaminhamentos_da_convocacao encaminhamento ON encaminhamento.id = avaliacao.encaminhamento_id
        WHERE publicacao.ato_id = NEW.ato_id
            AND publicacao.papel_do_item = 'PRELIMINAR'
            AND publicacao.processo_seletivo_id = encaminhamento.processo_seletivo_id
            AND publicacao.chamada_id = encaminhamento.chamada_id
            AND (publicacao.banca_id IS NULL OR publicacao.banca_id = encaminhamento.banca_id)) THEN
        RAISE EXCEPTION 'O ato não é a publicação do preliminar da chamada e da banca da avaliação.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_resultados_das_avaliacoes_publicacao';
    END IF;
    IF NEW.origem = 'PARECER' AND NOT EXISTS (
        SELECT 1 FROM selecao.avaliacoes_da_convocacao WHERE id = NEW.avaliacao_id AND parecer_vigente_id = NEW.parecer_id) THEN
        RAISE EXCEPTION 'O parecer não é o que vale para a avaliação.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_resultados_das_avaliacoes_parecer_vigente';
    END IF;
    RETURN NULL;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.resultados_das_avaliacoes', 'verificar_publicacao_do_resultado',
    $definicao$CREATE CONSTRAINT TRIGGER verificar_publicacao_do_resultado AFTER INSERT ON selecao.resultados_das_avaliacoes DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION selecao.verificar_publicacao_do_resultado()$definicao$);

-- A chamada e a banca do resultado são as do encaminhamento; trocá-lo mudaria o que já foi publicado.
CREATE OR REPLACE FUNCTION selecao.manter_encaminhamento_da_avaliacao() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'O encaminhamento da avaliação não muda.'
        USING ERRCODE = '23514', CONSTRAINT = 'ck_avaliacoes_da_convocacao_encaminhamento';
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.avaliacoes_da_convocacao', 'manter_encaminhamento_da_avaliacao',
    $definicao$CREATE TRIGGER manter_encaminhamento_da_avaliacao BEFORE UPDATE OF encaminhamento_id ON selecao.avaliacoes_da_convocacao FOR EACH ROW WHEN ((old.encaminhamento_id IS DISTINCT FROM new.encaminhamento_id)) EXECUTE FUNCTION selecao.manter_encaminhamento_da_avaliacao()$definicao$);
