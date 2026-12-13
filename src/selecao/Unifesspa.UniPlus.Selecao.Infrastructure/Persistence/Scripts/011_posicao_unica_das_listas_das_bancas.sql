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

-- A mesma modalidade do cadastro não pode ser declarada duas vezes na mesma banca, mesmo sob outro código. A restrição é adiada
-- para que a substituição das modalidades da banca, na mesma transação, confira só o estado final.
ALTER TABLE selecao.modalidades_da_banca_de_fase
    DROP CONSTRAINT IF EXISTS uq_modalidades_da_banca_de_fase_origem;
ALTER TABLE selecao.modalidades_da_banca_de_fase
    ADD CONSTRAINT uq_modalidades_da_banca_de_fase_origem
    UNIQUE (banca_requerida_id, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.modalidades_da_banca_de_etapa
    DROP CONSTRAINT IF EXISTS uq_modalidades_da_banca_de_etapa_origem;
ALTER TABLE selecao.modalidades_da_banca_de_etapa
    ADD CONSTRAINT uq_modalidades_da_banca_de_etapa_origem
    UNIQUE (banca_da_etapa_id, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED;

-- A posição de cada item de conferência é única na banca. Reordenar os itens atualiza a posição de linhas existentes na mesma
-- transação, e a restrição adiada confere só o estado final.
ALTER TABLE selecao.itens_de_conferencia_da_fase
    DROP CONSTRAINT IF EXISTS uq_itens_de_conferencia_da_fase_posicao;
ALTER TABLE selecao.itens_de_conferencia_da_fase
    ADD CONSTRAINT uq_itens_de_conferencia_da_fase_posicao
    UNIQUE (banca_requerida_id, posicao) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.itens_de_conferencia_da_etapa
    DROP CONSTRAINT IF EXISTS uq_itens_de_conferencia_da_etapa_posicao;
ALTER TABLE selecao.itens_de_conferencia_da_etapa
    ADD CONSTRAINT uq_itens_de_conferencia_da_etapa_posicao
    UNIQUE (banca_da_etapa_id, posicao) DEFERRABLE INITIALLY DEFERRED;

-- A mesma modalidade do cadastro não pode ser declarada duas vezes no mesmo item, mesmo sob outro código.
ALTER TABLE selecao.modalidades_do_item_de_fase
    DROP CONSTRAINT IF EXISTS uq_modalidades_do_item_de_fase_origem;
ALTER TABLE selecao.modalidades_do_item_de_fase
    ADD CONSTRAINT uq_modalidades_do_item_de_fase_origem
    UNIQUE (banca_id, item_chave, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED;

ALTER TABLE selecao.modalidades_do_item_de_etapa
    DROP CONSTRAINT IF EXISTS uq_modalidades_do_item_de_etapa_origem;
ALTER TABLE selecao.modalidades_do_item_de_etapa
    ADD CONSTRAINT uq_modalidades_do_item_de_etapa_origem
    UNIQUE (banca_id, item_chave, modalidade_origem_id) DEFERRABLE INITIALLY DEFERRED;
