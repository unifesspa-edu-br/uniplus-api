-- Um grupo de área do ENEM aparece uma vez por classificação. O índice combina a chave estrangeira com uma coluna do tipo
-- owned, o que o modelo do EF não expressa.

SELECT plataforma.garantir_indice('selecao.grupos_do_quadro_de_pesos', 'ix_grupos_do_quadro_de_pesos_classificacao_grupo',
    $definicao$CREATE UNIQUE INDEX ix_grupos_do_quadro_de_pesos_classificacao_grupo ON selecao.grupos_do_quadro_de_pesos USING btree (configuracao_classificacao_id, grupo_area_enem_codigo)$definicao$);
