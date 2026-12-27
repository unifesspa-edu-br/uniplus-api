SELECT plataforma.garantir_gatilho('selecao.documentos_reenviados_recurso', 'trg_documentos_reenviados_recurso_somente_insercao',
    $definicao$CREATE TRIGGER trg_documentos_reenviados_recurso_somente_insercao BEFORE DELETE OR UPDATE ON selecao.documentos_reenviados_recurso FOR EACH ROW EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);
SELECT plataforma.garantir_gatilho('selecao.documentos_reenviados_recurso', 'trg_documentos_reenviados_recurso_bloqueia_truncate',
    $definicao$CREATE TRIGGER trg_documentos_reenviados_recurso_bloqueia_truncate BEFORE TRUNCATE ON selecao.documentos_reenviados_recurso FOR EACH STATEMENT EXECUTE FUNCTION selecao.fn_proteger_historico_da_inscricao()$definicao$);

-- A banca, a exigência e a pessoa são as do item do parecer que não aceitou o documento, e o arquivo é do recurso da mesma inscrição.
CREATE OR REPLACE FUNCTION selecao.verificar_documento_reenviado_no_recurso() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM selecao.versoes_do_recurso versao
        JOIN selecao.recursos_apresentados recurso ON recurso.id = versao.recurso_id
        JOIN selecao.arquivos_da_apresentacao arquivo ON arquivo.id = NEW.arquivo_id
        JOIN selecao.apresentacoes_de_documento apresentacao ON apresentacao.id = arquivo.apresentacao_id
        JOIN selecao.itens_do_parecer item ON item.id = NEW.item_do_parecer_id
        JOIN selecao.pareceres_da_banca parecer ON parecer.id = item.parecer_id
        JOIN selecao.avaliacoes_da_convocacao avaliacao ON avaliacao.id = parecer.avaliacao_id
        JOIN selecao.encaminhamentos_da_convocacao encaminhamento ON encaminhamento.id = avaliacao.encaminhamento_id
        WHERE versao.id = NEW.versao_do_recurso_id
            AND apresentacao.recurso_id = recurso.id
            AND encaminhamento.inscricao_id = recurso.inscricao_id
            AND encaminhamento.banca_id = NEW.banca_id
            AND item.exigencia_id = NEW.exigencia_id
            AND item.ocorrencia_id IS NOT DISTINCT FROM NEW.ocorrencia_id) THEN
        RAISE EXCEPTION 'O documento reenviado não corresponde ao item do parecer nem ao recurso.'
            USING ERRCODE = '23514', CONSTRAINT = 'ck_documentos_reenviados_recurso_origem';
    END IF;
    RETURN NEW;
END;
$$;

SELECT plataforma.garantir_gatilho('selecao.documentos_reenviados_recurso', 'verificar_documento_reenviado_no_recurso',
    $definicao$CREATE TRIGGER verificar_documento_reenviado_no_recurso BEFORE INSERT ON selecao.documentos_reenviados_recurso FOR EACH ROW EXECUTE FUNCTION selecao.verificar_documento_reenviado_no_recurso()$definicao$);
