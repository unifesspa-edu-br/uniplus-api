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
