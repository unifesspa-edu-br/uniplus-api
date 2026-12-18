-- Somente leitura. Uso: psql -v ON_ERROR_STOP=1 -f 01-conferir-antes.sql
-- Antes da atualização, as contagens são históricas. Depois, incluem registros novos.
BEGIN TRANSACTION READ ONLY;

\echo '== 0. Conferência das tabelas e colunas necessárias'
SELECT esperado.tabela, esperado.coluna, c.column_name IS NOT NULL AS existe
FROM (VALUES
  ('geracoes_de_envio_ao_inep','id'), ('geracoes_de_envio_ao_inep','processo_seletivo_id'),
  ('geracoes_de_envio_ao_inep','etapa_processo_id'), ('geracoes_de_envio_ao_inep','edicao_codigo'),
  ('importacoes_de_notas_do_enem','id'), ('importacoes_de_notas_do_enem','processo_seletivo_id'),
  ('importacoes_de_notas_do_enem','etapa_processo_id'), ('importacoes_de_notas_do_enem','edicao_codigo'),
  ('importacoes_de_notas_do_enem','arquivo_hash')
) AS esperado(tabela, coluna)
LEFT JOIN information_schema.columns c ON c.table_schema = 'selecao'
  AND c.table_name = esperado.tabela AND c.column_name = esperado.coluna
ORDER BY 1, 2;

SELECT count(*) = 9 AS colunas_presentes FROM information_schema.columns
WHERE table_schema = 'selecao' AND (table_name, column_name) IN (
  ('geracoes_de_envio_ao_inep','id'), ('geracoes_de_envio_ao_inep','processo_seletivo_id'),
  ('geracoes_de_envio_ao_inep','etapa_processo_id'), ('geracoes_de_envio_ao_inep','edicao_codigo'),
  ('importacoes_de_notas_do_enem','id'), ('importacoes_de_notas_do_enem','processo_seletivo_id'),
  ('importacoes_de_notas_do_enem','etapa_processo_id'), ('importacoes_de_notas_do_enem','edicao_codigo'),
  ('importacoes_de_notas_do_enem','arquivo_hash')) \gset
\if :colunas_presentes
\echo '== 1. Quantidade por processo seletivo, etapa e edição'
SELECT processo_seletivo_id, etapa_processo_id, edicao_codigo,
       sum(envios) AS envios, sum(importacoes) AS importacoes
FROM (
  SELECT processo_seletivo_id, etapa_processo_id, edicao_codigo, count(*) AS envios, 0::bigint AS importacoes
  FROM selecao.geracoes_de_envio_ao_inep GROUP BY 1, 2, 3
  UNION ALL
  SELECT processo_seletivo_id, etapa_processo_id, edicao_codigo, 0::bigint, count(*)
  FROM selecao.importacoes_de_notas_do_enem GROUP BY 1, 2, 3
) contagens GROUP BY 1, 2, 3 ORDER BY 3, 1, 2;

\echo '== 2. Arquivos importados mais de uma vez na mesma edição'
SELECT processo_seletivo_id, etapa_processo_id, edicao_codigo,
       left(arquivo_hash, 8) AS inicio_do_resumo, count(*) AS quantidade
FROM selecao.importacoes_de_notas_do_enem
GROUP BY processo_seletivo_id, etapa_processo_id, edicao_codigo, arquivo_hash
HAVING count(*) > 1 ORDER BY edicao_codigo, processo_seletivo_id, etapa_processo_id;

\echo '== 3. Histórico das duas atualizações e colunas de origem'
SELECT to_regclass('plataforma."__EFMigrationsHistory"') IS NOT NULL AS historico_presente \gset
\if :historico_presente
SELECT esperado.atualizacao, h."MigrationId" IS NOT NULL AS aplicada
FROM (VALUES
  ('20261217185342_AdicionaPartesERecebimentosDoEnvioAoInep'),
  ('20261218013321_GuardaAOrigemDoEnvioAoInep')
) AS esperado(atualizacao)
LEFT JOIN plataforma."__EFMigrationsHistory" h ON h."MigrationId" = esperado.atualizacao
ORDER BY 1;
\else
\echo 'Tabela do histórico de atualizações ausente.'
\endif
SELECT esperado.coluna, c.column_name IS NOT NULL AS existe
FROM (VALUES ('banca_id'), ('tipo_fase_origem_id'), ('versao_configuracao_id')) AS esperado(coluna)
LEFT JOIN information_schema.columns c ON c.table_schema = 'selecao'
  AND c.table_name = 'geracoes_de_envio_ao_inep' AND c.column_name = esperado.coluna
ORDER BY 1;

\echo '== 4. Envios sem parte e importações sem recebimento'
SELECT to_regclass('selecao.inscricoes_na_parte_do_envio') IS NOT NULL AS tabela_de_partes_presente,
       to_regclass('selecao.recebimentos_de_parte_do_envio') IS NOT NULL AS tabela_de_recebimentos_presente;

SELECT to_regclass('selecao.inscricoes_na_parte_do_envio') IS NOT NULL
   AND to_regclass('selecao.recebimentos_de_parte_do_envio') IS NOT NULL AS tabelas_presentes,
   (SELECT count(*) = 2 FROM information_schema.columns WHERE table_schema = 'selecao'
     AND (table_name, column_name) IN (('inscricoes_na_parte_do_envio','geracao_de_envio_id'),
       ('recebimentos_de_parte_do_envio','importacao_id'))) AS colunas_das_partes_presentes \gset
\if :tabelas_presentes
\if :colunas_das_partes_presentes
SELECT 'envios sem parte' AS tipo, g.processo_seletivo_id, g.etapa_processo_id, g.edicao_codigo, count(*) AS quantidade
FROM selecao.geracoes_de_envio_ao_inep g
WHERE NOT EXISTS (SELECT 1 FROM selecao.inscricoes_na_parte_do_envio p WHERE p.geracao_de_envio_id = g.id)
GROUP BY 1, 2, 3, 4
UNION ALL
SELECT 'importações sem recebimento', i.processo_seletivo_id, i.etapa_processo_id, i.edicao_codigo, count(*)
FROM selecao.importacoes_de_notas_do_enem i
WHERE NOT EXISTS (SELECT 1 FROM selecao.recebimentos_de_parte_do_envio r WHERE r.importacao_id = i.id)
GROUP BY 1, 2, 3, 4 ORDER BY 4, 1, 2, 3;
\else
\echo 'Faltam colunas das tabelas de partes e recebimentos; pare e confira a estrutura.'
\endif
\else
\echo 'A atualização de partes ainda não foi aplicada ou está incompleta.'
\endif
\else
\echo 'Faltam colunas necessárias; resultados 1, 2, 3 e 4 não foram consultados. Pare e confira a estrutura.'
\endif
ROLLBACK;
