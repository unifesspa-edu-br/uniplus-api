-- Os índices vêm antes das chaves estrangeiras que dependem deles. O EF não permite configurar OnDelete no relacionamento de
-- tipo pertencente: por isso as chaves para o ato do processo também são declaradas aqui.
SELECT plataforma.garantir_indice('selecao.publicacoes_com_contexto', 'ux_publicacoes_com_contexto_ocorrencia',
    $definicao$CREATE UNIQUE INDEX ux_publicacoes_com_contexto_ocorrencia ON selecao.publicacoes_com_contexto USING btree (item_do_edital, chamada_id, ciclo, banca_id) NULLS NOT DISTINCT$definicao$);
SELECT plataforma.garantir_indice('selecao.publicacoes_com_contexto', 'uq_publicacoes_com_contexto_cadeia',
    $definicao$CREATE UNIQUE INDEX uq_publicacoes_com_contexto_cadeia ON selecao.publicacoes_com_contexto USING btree (ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo)$definicao$);
SELECT plataforma.garantir_indice('selecao.publicacoes_com_contexto', 'uq_publicacoes_com_contexto_banca',
    $definicao$CREATE UNIQUE INDEX uq_publicacoes_com_contexto_banca ON selecao.publicacoes_com_contexto USING btree (ato_id, banca_id)$definicao$);
SELECT plataforma.garantir_indice('selecao.publicacoes_com_contexto', 'uq_publicacoes_com_contexto_papel_na_chamada',
    $definicao$CREATE UNIQUE INDEX uq_publicacoes_com_contexto_papel_na_chamada ON selecao.publicacoes_com_contexto USING btree (ato_id, processo_seletivo_id, chamada_id, papel_do_item)$definicao$);

SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_ato_do_processo',
    $definicao$FOREIGN KEY (ato_id) REFERENCES selecao.atos_do_processo(id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_ato',
    $definicao$FOREIGN KEY (ato_id, processo_seletivo_id, tipo_de_ato_do_item, ato_original_com_contexto) REFERENCES selecao.atos_do_processo(id, processo_seletivo_id, tipo_codigo, aceita_identidade_com_contexto) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_processo',
    $definicao$FOREIGN KEY (processo_seletivo_id) REFERENCES selecao.processos_seletivos(id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_versao',
    $definicao$FOREIGN KEY (versao_configuracao_id, processo_seletivo_id) REFERENCES selecao.versoes_configuracao(id, processo_seletivo_id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_banca',
    $definicao$FOREIGN KEY (banca_id, processo_seletivo_id) REFERENCES selecao.bancas(id, processo_seletivo_id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_antecessora',
    $definicao$FOREIGN KEY (antecessora_ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo_da_antecessora) REFERENCES selecao.publicacoes_com_contexto(ato_id, processo_seletivo_id, item_do_edital, chamada_id, publicada_por_banca, ciclo) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.publicacoes_com_contexto', 'fk_publicacoes_com_contexto_antecessora_banca',
    $definicao$FOREIGN KEY (antecessora_ato_id, banca_id) REFERENCES selecao.publicacoes_com_contexto(ato_id, banca_id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.preliminares_do_definitivo', 'fk_preliminares_do_definitivo_ato_do_processo',
    $definicao$FOREIGN KEY (ato_definitivo_id) REFERENCES selecao.atos_do_processo(id) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.preliminares_do_definitivo', 'fk_preliminares_do_definitivo_preliminar',
    $definicao$FOREIGN KEY (ato_preliminar_id, processo_seletivo_id, chamada_id, papel_do_preliminar) REFERENCES selecao.publicacoes_com_contexto(ato_id, processo_seletivo_id, chamada_id, papel_do_item) ON DELETE RESTRICT$definicao$);
SELECT plataforma.garantir_restricao('selecao.preliminares_do_definitivo', 'fk_preliminares_do_definitivo_definitivo',
    $definicao$FOREIGN KEY (ato_definitivo_id, processo_seletivo_id, chamada_id, papel_do_definitivo) REFERENCES selecao.publicacoes_com_contexto(ato_id, processo_seletivo_id, chamada_id, papel_do_item) DEFERRABLE INITIALLY DEFERRED$definicao$);
