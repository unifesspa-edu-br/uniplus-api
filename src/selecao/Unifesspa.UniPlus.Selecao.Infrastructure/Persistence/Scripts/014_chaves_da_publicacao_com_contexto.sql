-- O EF não permite configurar OnDelete no relacionamento de tipo pertencente.
DO $$
BEGIN
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_ato_do_processo' AND confdeltype <> 'r') THEN
        ALTER TABLE selecao.publicacoes_com_contexto DROP CONSTRAINT fk_publicacoes_com_contexto_ato_do_processo;
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_ato_do_processo
            FOREIGN KEY (ato_id) REFERENCES selecao.atos_do_processo (id) ON DELETE RESTRICT;
    END IF;
    IF EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.preliminares_do_definitivo'::regclass AND conname = 'fk_preliminares_do_definitivo_ato_do_processo' AND confdeltype <> 'r') THEN
        ALTER TABLE selecao.preliminares_do_definitivo DROP CONSTRAINT fk_preliminares_do_definitivo_ato_do_processo;
        ALTER TABLE selecao.preliminares_do_definitivo ADD CONSTRAINT fk_preliminares_do_definitivo_ato_do_processo
            FOREIGN KEY (ato_definitivo_id) REFERENCES selecao.atos_do_processo (id) ON DELETE RESTRICT;
    END IF;
END $$;

CREATE UNIQUE INDEX IF NOT EXISTS ux_publicacoes_com_contexto_ocorrencia
    ON selecao.publicacoes_com_contexto (item_do_edital, chamada_id, ciclo, banca_id) NULLS NOT DISTINCT;
CREATE UNIQUE INDEX IF NOT EXISTS uq_publicacoes_com_contexto_cadeia
    ON selecao.publicacoes_com_contexto (ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo);
CREATE UNIQUE INDEX IF NOT EXISTS uq_publicacoes_com_contexto_banca
    ON selecao.publicacoes_com_contexto (ato_id, banca_id);
CREATE UNIQUE INDEX IF NOT EXISTS uq_publicacoes_com_contexto_papel_na_chamada
    ON selecao.publicacoes_com_contexto (ato_id, processo_seletivo_id, chamada_id, papel_do_item);

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_ato') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_ato
            FOREIGN KEY (ato_id, processo_seletivo_id, tipo_de_ato_do_item, ato_original_com_contexto) REFERENCES selecao.atos_do_processo (id, processo_seletivo_id, tipo_codigo, aceita_identidade_com_contexto) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_processo') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_processo
            FOREIGN KEY (processo_seletivo_id) REFERENCES selecao.processos_seletivos (id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_versao') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_versao
            FOREIGN KEY (versao_configuracao_id, processo_seletivo_id) REFERENCES selecao.versoes_configuracao (id, processo_seletivo_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_banca') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_banca
            FOREIGN KEY (banca_id, processo_seletivo_id) REFERENCES selecao.bancas (id, processo_seletivo_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_antecessora') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_antecessora
            FOREIGN KEY (antecessora_ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo_da_antecessora) REFERENCES selecao.publicacoes_com_contexto (ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.publicacoes_com_contexto'::regclass AND conname = 'fk_publicacoes_com_contexto_antecessora_banca') THEN
        ALTER TABLE selecao.publicacoes_com_contexto ADD CONSTRAINT fk_publicacoes_com_contexto_antecessora_banca
            FOREIGN KEY (antecessora_ato_id, banca_id) REFERENCES selecao.publicacoes_com_contexto (ato_id, banca_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.preliminares_do_definitivo'::regclass AND conname = 'fk_preliminares_do_definitivo_preliminar') THEN
        ALTER TABLE selecao.preliminares_do_definitivo ADD CONSTRAINT fk_preliminares_do_definitivo_preliminar
            FOREIGN KEY (ato_preliminar_id, processo_seletivo_id, chamada_id, papel_do_preliminar) REFERENCES selecao.publicacoes_com_contexto (ato_id, processo_seletivo_id, chamada_id, papel_do_item) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conrelid = 'selecao.preliminares_do_definitivo'::regclass AND conname = 'fk_preliminares_do_definitivo_definitivo') THEN
        ALTER TABLE selecao.preliminares_do_definitivo ADD CONSTRAINT fk_preliminares_do_definitivo_definitivo
            FOREIGN KEY (ato_definitivo_id, processo_seletivo_id, chamada_id, papel_do_definitivo) REFERENCES selecao.publicacoes_com_contexto (ato_id, processo_seletivo_id, chamada_id, papel_do_item) ON DELETE NO ACTION DEFERRABLE INITIALLY DEFERRED;
    END IF;
END $$;
