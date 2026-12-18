-- Somente leitura. Mostra o que a fila de e-mail guarda no formato antigo antes da troca de versão.
-- Uso: psql -v ON_ERROR_STOP=1 -v tipo='<message_type do pedido antigo>' -f 01-conferir-antes.sql
-- O valor de :tipo vem do primeiro resultado abaixo (o tipo cujo nome termina em EnviarEmail).
\echo '== 0. Tipos de mensagem presentes nas tabelas (confirme qual é o pedido antigo de e-mail)'
SELECT 'wolverine_dead_letters' AS tabela, message_type, count(*) FROM wolverine.wolverine_dead_letters GROUP BY message_type
UNION ALL SELECT 'wolverine_incoming_envelopes', message_type, count(*) FROM wolverine.wolverine_incoming_envelopes GROUP BY message_type
UNION ALL SELECT 'wolverine_outgoing_envelopes', message_type, count(*) FROM wolverine.wolverine_outgoing_envelopes GROUP BY message_type
UNION ALL SELECT 'wolverine_queue_email_envio', message_type, count(*) FROM wolverine_queues.wolverine_queue_email_envio GROUP BY message_type
UNION ALL SELECT 'wolverine_queue_email_envio_scheduled', message_type, count(*) FROM wolverine_queues.wolverine_queue_email_envio_scheduled GROUP BY message_type
ORDER BY 1, 2;

\echo '== 1. Pedidos antigos de e-mail por tabela (o que precisa estar zerado antes de limpar, exceto mortas e recebidos concluídos)'
SELECT 'mortas' AS onde, count(*) FROM wolverine.wolverine_dead_letters WHERE message_type = :'tipo'
UNION ALL SELECT 'recebidos', count(*) FROM wolverine.wolverine_incoming_envelopes WHERE message_type = :'tipo'
UNION ALL SELECT 'saida', count(*) FROM wolverine.wolverine_outgoing_envelopes WHERE message_type = :'tipo'
UNION ALL SELECT 'fila', count(*) FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type = :'tipo'
UNION ALL SELECT 'fila_agendada', count(*) FROM wolverine_queues.wolverine_queue_email_envio_scheduled WHERE message_type = :'tipo';

\echo '== 2. Recebidos por situação (status): só os já tratados (Handled) podem ser limpos'
SELECT status, count(*) FROM wolverine.wolverine_incoming_envelopes WHERE message_type = :'tipo' GROUP BY status ORDER BY status;

\echo '== 3. Colunas que o roteiro usa (confirme que existem com estes nomes antes de limpar)'
SELECT table_schema, table_name, column_name FROM information_schema.columns
WHERE (table_schema, table_name) IN (('wolverine','wolverine_dead_letters'),('wolverine','wolverine_incoming_envelopes'),
  ('wolverine','wolverine_outgoing_envelopes'),('wolverine_queues','wolverine_queue_email_envio'),('wolverine_queues','wolverine_queue_email_envio_scheduled'))
  AND column_name IN ('id','body','message_type','status','exception_type','exception_message','attempts')
ORDER BY 1, 2, 3;

\echo '== 4. Pedidos antigos pendentes por tentativa (NULL: tentativa indisponível nas filas)'
-- attempts é a contagem armazenada; ela pode não refletir uma tentativa em curso.
SELECT 'recebidos_nao_tratados' AS onde, attempts, count(*)
FROM wolverine.wolverine_incoming_envelopes
WHERE message_type = :'tipo' AND status <> 'Handled'
GROUP BY attempts
UNION ALL
SELECT 'saida', attempts, count(*) FROM wolverine.wolverine_outgoing_envelopes
WHERE message_type = :'tipo' GROUP BY attempts
UNION ALL
SELECT 'fila', NULL::integer, count(*) FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type = :'tipo'
UNION ALL
SELECT 'fila_agendada', NULL::integer, count(*) FROM wolverine_queues.wolverine_queue_email_envio_scheduled WHERE message_type = :'tipo'
ORDER BY 1, 2;

\echo '== 5. Recebidos tratados com corpo antigo'
SELECT count(*) AS recebidos_com_corpo FROM wolverine.wolverine_incoming_envelopes
WHERE message_type = :'tipo' AND status = 'Handled' AND length(body) > 0;

-- A finalidade e MensagemId estão dentro do body binário do Wolverine. Não há extração validada aqui.
-- Não interprete o body inteiro como JSON nem imprima seu conteúdo: ele contém dados de e-mail.
