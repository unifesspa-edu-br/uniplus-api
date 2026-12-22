-- Limpa o conteúdo do pedido antigo de e-mail depois que a fila foi esvaziada com a versão antiga e a versão antiga foi parada.
-- NÃO roda sem ordem expressa do líder técnico, no terminal de quem executa. Só depois de 01-conferir-antes.sql sem condição de parada.
-- Uso: psql -v ON_ERROR_STOP=1 -v tipo='<message_type do pedido antigo>' -f 02-limpar.sql
-- O script abre uma transação, confere as contagens e termina em ROLLBACK. Para confirmar, repita com -v confirmar=1.
-- Código de saída diferente de 0 significa parada.
\if :ON_ERROR_STOP
\else
  -- Sem ON_ERROR_STOP o erro de uma parada não interromperia o script. Liga a opção para recusar com código diferente de 0.
  \set ON_ERROR_STOP 1
  DO $$ BEGIN RAISE EXCEPTION 'PARE: rode com -v ON_ERROR_STOP=1. Nada foi alterado.'; END $$;
\endif
\if :{?confirmar}
\else
  \set confirmar 0
\endif

BEGIN;

-- Condição de parada: ainda há pedido de e-mail a processar (saída, fila ou fila agendada) ou recebido ainda não tratado.
SELECT (
    (SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes WHERE message_type = :'tipo')
  + (SELECT count(*) FROM wolverine_queues.wolverine_queue_email_envio WHERE message_type = :'tipo')
  + (SELECT count(*) FROM wolverine_queues.wolverine_queue_email_envio_scheduled WHERE message_type = :'tipo')
  + (SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE message_type = :'tipo' AND status <> 'Handled')
) > 0 AS ha_pedido_a_processar \gset
\if :ha_pedido_a_processar
  ROLLBACK;
  DO $$ BEGIN RAISE EXCEPTION 'PARE: ainda há pedido antigo de e-mail a processar. Consulte o líder técnico. Nada foi alterado.'; END $$;
\endif

\echo '== Contagens antes'
SELECT 'mortas' AS onde, count(*) FROM wolverine.wolverine_dead_letters WHERE message_type = :'tipo'
UNION ALL SELECT 'recebidos_tratados', count(*) FROM wolverine.wolverine_incoming_envelopes WHERE message_type = :'tipo' AND status = 'Handled';

-- Mortas: apaga a linha inteira (o corpo e o texto da exceção podem trazer endereço). Só entra aqui o que a coordenação
-- liberou para descarte; se alguma morta precisa ser reapresentada, PARE e consulte o líder técnico.
DELETE FROM wolverine.wolverine_dead_letters WHERE message_type = :'tipo';

-- Recebidos já tratados: o Wolverine mantém a linha como marca de "já processado"; só o corpo é esvaziado.
UPDATE wolverine.wolverine_incoming_envelopes SET body = '\x'::bytea
WHERE message_type = :'tipo' AND status = 'Handled';

\echo '== Contagens depois (tudo deve estar zerado nas duas linhas abaixo)'
SELECT 'mortas' AS onde, count(*) FROM wolverine.wolverine_dead_letters WHERE message_type = :'tipo'
UNION ALL SELECT 'recebidos_com_corpo', count(*) FROM wolverine.wolverine_incoming_envelopes
  WHERE message_type = :'tipo' AND length(body) > 0;

\if :confirmar
  \echo '== COMMIT'
  COMMIT;
\else
  \echo '== ROLLBACK (ensaio). Repita com -v confirmar=1 para confirmar.'
  ROLLBACK;
\endif
