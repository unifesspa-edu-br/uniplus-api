-- Reordenar a lista das bancas que publicam uma publicação prevista atualiza a posição de linhas existentes na mesma
-- transação. As restrições adiadas conferem a unicidade da posição no estado final da transação.
ALTER TABLE selecao.bancas_da_publicacao_da_fase
    DROP CONSTRAINT IF EXISTS uq_bancas_da_publicacao_da_fase_posicao;
ALTER TABLE selecao.bancas_da_publicacao_da_fase
    ADD CONSTRAINT uq_bancas_da_publicacao_da_fase_posicao
    UNIQUE (publicacao_prevista_id, posicao) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.bancas_da_publicacao_da_etapa
    DROP CONSTRAINT IF EXISTS uq_bancas_da_publicacao_da_etapa_posicao;
ALTER TABLE selecao.bancas_da_publicacao_da_etapa
    ADD CONSTRAINT uq_bancas_da_publicacao_da_etapa_posicao
    UNIQUE (publicacao_prevista_id, posicao) DEFERRABLE INITIALLY DEFERRED;

-- A mesma banca não pode aparecer duas vezes na publicação. Pendentes com banca_id nulo são permitidos,
-- pois o PostgreSQL não considera nulos iguais; a conferência ocorre no fim da transação.
ALTER TABLE selecao.bancas_da_publicacao_da_fase
    DROP CONSTRAINT IF EXISTS ux_bancas_da_publicacao_da_fase_banca;
ALTER TABLE selecao.bancas_da_publicacao_da_fase
    ADD CONSTRAINT ux_bancas_da_publicacao_da_fase_banca
    UNIQUE (publicacao_prevista_id, banca_id) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.bancas_da_publicacao_da_etapa
    DROP CONSTRAINT IF EXISTS ux_bancas_da_publicacao_da_etapa_banca;
ALTER TABLE selecao.bancas_da_publicacao_da_etapa
    ADD CONSTRAINT ux_bancas_da_publicacao_da_etapa_banca
    UNIQUE (publicacao_prevista_id, banca_id) DEFERRABLE INITIALLY DEFERRED;

-- A mesma modalidade do cadastro não pode ser declarada duas vezes na mesma banca, mesmo sob outro código. A restrição é adiada
-- para que a substituição das modalidades da banca, na mesma transação, confira só o estado final.
ALTER TABLE selecao.modalidades_da_banca
    DROP CONSTRAINT IF EXISTS uq_modalidades_da_banca_origem;
ALTER TABLE selecao.modalidades_da_banca
    ADD CONSTRAINT uq_modalidades_da_banca_origem
    UNIQUE (banca_id, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.modalidades_da_banca
    DROP CONSTRAINT IF EXISTS uq_modalidades_da_banca_posicao;
ALTER TABLE selecao.modalidades_da_banca
    ADD CONSTRAINT uq_modalidades_da_banca_posicao
    UNIQUE (banca_id, posicao) DEFERRABLE INITIALLY DEFERRED;

-- A posição de cada item de conferência é única na banca. Reordenar os itens atualiza a posição de linhas existentes na mesma
-- transação, e a restrição adiada confere só o estado final.
ALTER TABLE selecao.itens_de_conferencia_da_banca
    DROP CONSTRAINT IF EXISTS uq_itens_de_conferencia_da_banca_posicao;
ALTER TABLE selecao.itens_de_conferencia_da_banca
    ADD CONSTRAINT uq_itens_de_conferencia_da_banca_posicao
    UNIQUE (banca_id, posicao) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.itens_de_conferencia_da_banca
    DROP CONSTRAINT IF EXISTS uq_itens_de_conferencia_da_banca_chave;
ALTER TABLE selecao.itens_de_conferencia_da_banca
    ADD CONSTRAINT uq_itens_de_conferencia_da_banca_chave
    UNIQUE (banca_id, chave_local) DEFERRABLE INITIALLY DEFERRED;

-- As posições das comparações e dos valores são únicas no estado final da transação.
ALTER TABLE selecao.condicoes_do_item_da_banca
    DROP CONSTRAINT IF EXISTS uq_condicoes_do_item_da_banca_posicao;
ALTER TABLE selecao.condicoes_do_item_da_banca
    ADD CONSTRAINT uq_condicoes_do_item_da_banca_posicao
    UNIQUE (item_id, alternativa, posicao) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.valores_da_condicao_do_item
    DROP CONSTRAINT IF EXISTS uq_valores_da_condicao_do_item_posicao;
ALTER TABLE selecao.valores_da_condicao_do_item
    ADD CONSTRAINT uq_valores_da_condicao_do_item_posicao
    UNIQUE (condicao_id, posicao) DEFERRABLE INITIALLY DEFERRED;
