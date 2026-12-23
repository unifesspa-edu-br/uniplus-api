-- A restrição é adiada para permitir substituir as regras na mesma transação.
SELECT plataforma.garantir_restricao('selecao.regras_de_comprovacao', 'ex_regras_comprovacao_itens_ordem',
    $definicao$EXCLUDE USING gist (regra_que_contem_id WITH =, ordem WITH =) WHERE ((regra_que_contem_id IS NOT NULL)) DEFERRABLE INITIALLY DEFERRED$definicao$);

SELECT plataforma.garantir_restricao('selecao.regras_de_comprovacao', 'ex_regras_comprovacao_sem_grupo_ordem',
    $definicao$EXCLUDE USING gist (processo_seletivo_id WITH =, ordem WITH =) WHERE ((regra_que_contem_id IS NULL)) DEFERRABLE INITIALLY DEFERRED$definicao$);
