SELECT plataforma.garantir_gatilho('selecao.conclusoes_da_pre_analise', 'trg_conclusoes_da_pre_analise_somente_insercao',
    $definicao$CREATE TRIGGER trg_conclusoes_da_pre_analise_somente_insercao BEFORE DELETE OR UPDATE ON selecao.conclusoes_da_pre_analise FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.conclusoes_da_pre_analise', 'trg_conclusoes_da_pre_analise_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_conclusoes_da_pre_analise_bloqueia_truncate BEFORE TRUNCATE ON selecao.conclusoes_da_pre_analise FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.pedidos_de_reenvio', 'trg_pedidos_de_reenvio_somente_insercao',
    $definicao$CREATE TRIGGER trg_pedidos_de_reenvio_somente_insercao BEFORE DELETE OR UPDATE ON selecao.pedidos_de_reenvio FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.pedidos_de_reenvio', 'trg_pedidos_de_reenvio_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_pedidos_de_reenvio_bloqueia_truncate BEFORE TRUNCATE ON selecao.pedidos_de_reenvio FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_do_pedido_de_reenvio', 'trg_itens_do_pedido_de_reenvio_somente_insercao',
    $definicao$CREATE TRIGGER trg_itens_do_pedido_de_reenvio_somente_insercao BEFORE DELETE OR UPDATE ON selecao.itens_do_pedido_de_reenvio FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.itens_do_pedido_de_reenvio', 'trg_itens_do_pedido_de_reenvio_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_itens_do_pedido_de_reenvio_bloqueia_truncate BEFORE TRUNCATE ON selecao.itens_do_pedido_de_reenvio FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.reaberturas_da_pre_analise', 'trg_reaberturas_da_pre_analise_somente_insercao',
    $definicao$CREATE TRIGGER trg_reaberturas_da_pre_analise_somente_insercao BEFORE DELETE OR UPDATE ON selecao.reaberturas_da_pre_analise FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.reaberturas_da_pre_analise', 'trg_reaberturas_da_pre_analise_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_reaberturas_da_pre_analise_bloqueia_truncate BEFORE TRUNCATE ON selecao.reaberturas_da_pre_analise FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- O comprovante do pedido é da inscrição, da convocação e do formulário avaliados, e está entre os conferidos na conclusão. A
-- linha que o gatilho não vê é recusada, porque a chave estrangeira esperaria por ela e a aceitaria sem conferir.
CREATE OR REPLACE FUNCTION selecao.verificar_comprovante_do_pedido_de_reenvio() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NEW.comprovante_id IS NOT NULL AND NOT EXISTS (
        SELECT 1
        FROM selecao.conclusoes_da_pre_analise conclusao
        JOIN selecao.avaliacoes_da_convocacao avaliacao ON avaliacao.id = conclusao.avaliacao_id
        JOIN selecao.encaminhamentos_da_convocacao encaminhamento ON encaminhamento.id = avaliacao.encaminhamento_id
        JOIN selecao.comprovantes_inscricao comprovante ON comprovante.inscricao_id = encaminhamento.inscricao_id
        WHERE conclusao.id = NEW.conclusao_id
          AND comprovante.id = NEW.comprovante_id
          AND comprovante.convocacao_id = encaminhamento.convocacao_id
          AND comprovante.formulario_codigo = NEW.formulario_codigo
          AND comprovante.id = ANY (conclusao.comprovantes_conferidos)) THEN
        RAISE EXCEPTION 'O comprovante do pedido não é do formulário conferido na convocação avaliada.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_pedidos_de_reenvio_comprovante';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.pedidos_de_reenvio', 'verificar_comprovante_do_pedido_de_reenvio',
    $definicao$CREATE TRIGGER verificar_comprovante_do_pedido_de_reenvio BEFORE INSERT ON selecao.pedidos_de_reenvio FOR EACH ROW EXECUTE FUNCTION selecao.verificar_comprovante_do_pedido_de_reenvio()$definicao$);

SELECT plataforma.garantir_gatilho('selecao.documentos_da_pre_analise', 'trg_documentos_da_pre_analise_somente_insercao',
    $definicao$CREATE TRIGGER trg_documentos_da_pre_analise_somente_insercao BEFORE DELETE OR UPDATE ON selecao.documentos_da_pre_analise FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.documentos_da_pre_analise', 'trg_documentos_da_pre_analise_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_documentos_da_pre_analise_bloqueia_truncate BEFORE TRUNCATE ON selecao.documentos_da_pre_analise FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- O comprovante do documento é da inscrição avaliada e está entre os conferidos na conclusão. A convocação não precisa ser a
-- mesma, porque o documento pode vir de um envio anterior.
CREATE OR REPLACE FUNCTION selecao.verificar_comprovante_do_documento_da_pre_analise() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM selecao.conclusoes_da_pre_analise conclusao
        JOIN selecao.avaliacoes_da_convocacao avaliacao ON avaliacao.id = conclusao.avaliacao_id
        JOIN selecao.encaminhamentos_da_convocacao encaminhamento ON encaminhamento.id = avaliacao.encaminhamento_id
        JOIN selecao.comprovantes_inscricao comprovante ON comprovante.inscricao_id = encaminhamento.inscricao_id
        WHERE conclusao.id = NEW.conclusao_id
          AND comprovante.id = NEW.comprovante_id
          AND comprovante.id = ANY (conclusao.comprovantes_conferidos)) THEN
        RAISE EXCEPTION 'O comprovante do documento não é da inscrição avaliada ou não foi conferido na conclusão.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_documentos_da_pre_analise_comprovante';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.documentos_da_pre_analise', 'verificar_comprovante_do_documento_da_pre_analise',
    $definicao$CREATE TRIGGER verificar_comprovante_do_documento_da_pre_analise BEFORE INSERT ON selecao.documentos_da_pre_analise FOR EACH ROW EXECUTE FUNCTION selecao.verificar_comprovante_do_documento_da_pre_analise()$definicao$);
