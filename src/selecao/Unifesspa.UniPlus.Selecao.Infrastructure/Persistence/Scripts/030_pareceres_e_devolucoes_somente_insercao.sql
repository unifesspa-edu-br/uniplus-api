SELECT plataforma.garantir_gatilho('selecao.pareceres_da_banca', 'trg_pareceres_da_banca_somente_insercao',
    $definicao$CREATE TRIGGER trg_pareceres_da_banca_somente_insercao BEFORE DELETE OR UPDATE ON selecao.pareceres_da_banca FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.pareceres_da_banca', 'trg_pareceres_da_banca_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_pareceres_da_banca_bloqueia_truncate BEFORE TRUNCATE ON selecao.pareceres_da_banca FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_do_parecer', 'trg_itens_do_parecer_somente_insercao',
    $definicao$CREATE TRIGGER trg_itens_do_parecer_somente_insercao BEFORE DELETE OR UPDATE ON selecao.itens_do_parecer FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_do_parecer', 'trg_itens_do_parecer_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_itens_do_parecer_bloqueia_truncate BEFORE TRUNCATE ON selecao.itens_do_parecer FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.devolucoes_da_avaliacao', 'trg_devolucoes_da_avaliacao_somente_insercao',
    $definicao$CREATE TRIGGER trg_devolucoes_da_avaliacao_somente_insercao BEFORE DELETE OR UPDATE ON selecao.devolucoes_da_avaliacao FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.devolucoes_da_avaliacao', 'trg_devolucoes_da_avaliacao_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_devolucoes_da_avaliacao_bloqueia_truncate BEFORE TRUNCATE ON selecao.devolucoes_da_avaliacao FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- O que envolve outras linhas e não cabe em CHECK se confere na inclusão, já que as linhas não mudam depois. A conferência exige
-- enxergar o vínculo certo: a linha que o gatilho não vê, por não existir ou não ter sido confirmada, é recusada, porque a chave
-- estrangeira esperaria por ela e a aceitaria sem conferir.
CREATE OR REPLACE FUNCTION selecao.verificar_sequencia_do_parecer() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.parecer_substituido_id IS NOT NULL AND NOT EXISTS (
        SELECT 1 FROM selecao.pareceres_da_banca WHERE id = NEW.parecer_substituido_id AND numero::bigint + 1 = NEW.numero) THEN
        RAISE EXCEPTION 'O número do parecer deve ser o do substituído mais um.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_pareceres_da_banca_sequencia';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.pareceres_da_banca', 'verificar_sequencia_do_parecer',
    $definicao$CREATE TRIGGER verificar_sequencia_do_parecer BEFORE INSERT ON selecao.pareceres_da_banca FOR EACH ROW EXECUTE FUNCTION selecao.verificar_sequencia_do_parecer()$definicao$);

CREATE OR REPLACE FUNCTION selecao.verificar_comprovante_do_item_do_parecer() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM selecao.pareceres_da_banca parecer
        JOIN selecao.avaliacoes_da_convocacao avaliacao ON avaliacao.id = parecer.avaliacao_id
        JOIN selecao.encaminhamentos_da_convocacao encaminhamento ON encaminhamento.id = avaliacao.encaminhamento_id
        JOIN selecao.comprovantes_inscricao comprovante ON comprovante.inscricao_id = encaminhamento.inscricao_id
        WHERE parecer.id = NEW.parecer_id AND comprovante.id = NEW.comprovante_id) THEN
        RAISE EXCEPTION 'O comprovante não é da inscrição avaliada.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_itens_do_parecer_comprovante';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.itens_do_parecer', 'verificar_comprovante_do_item_do_parecer',
    $definicao$CREATE TRIGGER verificar_comprovante_do_item_do_parecer BEFORE INSERT ON selecao.itens_do_parecer FOR EACH ROW EXECUTE FUNCTION selecao.verificar_comprovante_do_item_do_parecer()$definicao$);
