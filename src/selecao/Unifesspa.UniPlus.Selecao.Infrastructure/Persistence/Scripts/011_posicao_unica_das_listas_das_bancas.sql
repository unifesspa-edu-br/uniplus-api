-- Reordenar a lista das bancas que publicam uma publicação prevista atualiza a posição de linhas existentes na mesma
-- transação. As restrições adiadas conferem a unicidade da posição no estado final da transação.
SELECT plataforma.garantir_restricao('selecao.bancas_da_publicacao_da_fase', 'uq_bancas_da_publicacao_da_fase_posicao',
    $definicao$UNIQUE (publicacao_prevista_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.bancas_da_publicacao_da_etapa', 'uq_bancas_da_publicacao_da_etapa_posicao',
    $definicao$UNIQUE (publicacao_prevista_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);

-- A mesma banca não pode aparecer duas vezes na publicação. Pendentes com banca_id nulo são permitidos,
-- pois o PostgreSQL não considera nulos iguais; a conferência ocorre no fim da transação.
SELECT plataforma.garantir_restricao('selecao.bancas_da_publicacao_da_fase', 'ux_bancas_da_publicacao_da_fase_banca',
    $definicao$UNIQUE (publicacao_prevista_id, banca_id) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.bancas_da_publicacao_da_etapa', 'ux_bancas_da_publicacao_da_etapa_banca',
    $definicao$UNIQUE (publicacao_prevista_id, banca_id) DEFERRABLE INITIALLY DEFERRED$definicao$);

-- A mesma modalidade do cadastro não pode ser declarada duas vezes na mesma banca, mesmo sob outro código. A restrição é adiada
-- para que a substituição das modalidades da banca, na mesma transação, confira só o estado final.
SELECT plataforma.garantir_restricao('selecao.modalidades_da_banca', 'uq_modalidades_da_banca_origem',
    $definicao$UNIQUE (banca_id, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.modalidades_da_banca', 'uq_modalidades_da_banca_posicao',
    $definicao$UNIQUE (banca_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);

-- A posição de cada item de conferência é única na banca. Reordenar os itens atualiza a posição de linhas existentes na mesma
-- transação, e a restrição adiada confere só o estado final.
SELECT plataforma.garantir_restricao('selecao.itens_de_conferencia_da_banca', 'uq_itens_de_conferencia_da_banca_posicao',
    $definicao$UNIQUE (banca_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.itens_de_conferencia_da_banca', 'uq_itens_de_conferencia_da_banca_chave',
    $definicao$UNIQUE (banca_id, chave_local) DEFERRABLE INITIALLY DEFERRED$definicao$);

-- As posições das comparações e dos valores são únicas no estado final da transação.
SELECT plataforma.garantir_restricao('selecao.condicoes_do_item_da_banca', 'uq_condicoes_do_item_da_banca_posicao',
    $definicao$UNIQUE (item_id, alternativa, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.valores_da_condicao_do_item', 'uq_valores_da_condicao_do_item_posicao',
    $definicao$UNIQUE (condicao_id, posicao) DEFERRABLE INITIALLY DEFERRED$definicao$);
