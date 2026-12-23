-- Reordenar etapas, itens e níveis, ou trocar rótulos de níveis, altera linhas existentes na mesma
-- transação. As restrições adiadas conferem a unicidade no estado final da transação.
DROP INDEX IF EXISTS selecao.ix_etapas_processo_processo_seletivo_id_ordem;
SELECT plataforma.garantir_restricao('selecao.etapas_processo', 'uq_etapas_processo_processo_ordem',
    $definicao$UNIQUE (processo_seletivo_id, ordem) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.itens_de_avaliacao_da_etapa', 'uq_itens_de_avaliacao_da_etapa_ordem',
    $definicao$UNIQUE (etapa_processo_id, ordem) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.niveis_de_atendimento_da_etapa', 'uq_niveis_atendimento_etapa_ordem',
    $definicao$UNIQUE (etapa_processo_id, ordem) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.niveis_de_atendimento_da_etapa', 'uq_niveis_atendimento_etapa_rotulo',
    $definicao$UNIQUE (etapa_processo_id, rotulo) DEFERRABLE INITIALLY DEFERRED$definicao$);
