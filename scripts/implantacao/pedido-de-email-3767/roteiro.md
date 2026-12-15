# Troca de versão da fila de e-mail (api#3767): roteiro da etapa do pipeline

Objetivo: depois da troca de versão, nenhuma tabela da fila de mensagens guarda endereço, assunto ou texto de e-mail no formato antigo. A versão nova entrega só referências (ADR-0192).

**Nada deste roteiro roda na PRD sem ordem expressa do líder técnico, dada no terminal de quem executa.** No HML, a DEVOPS roda o roteiro inteiro como ensaio antes.

Pré-requisitos: chave `uniplus-email-aesgcm` e política no Vault (uniplus-infra#877); imagem nova pronta; o tipo da mensagem antiga conferido no passo 1.

## Passos

1. **Conferir (somente leitura).** Rode `01-conferir-antes.sql`. Anote o `message_type` do pedido antigo (nome termina em `EnviarEmail`), as contagens por tabela e as situações dos recebidos. Confirme que as colunas existem com os nomes usados (resultado 3).
2. **Fechar a entrada.** Impedir novos pedidos de e-mail: colocar o sistema em manutenção para as operações que enviam aviso (meio escolhido pela DEVOPS: rota da API, interface ou rotinas em segundo plano). A versão antiga continua ligada só para processar o que já está na fila até o aceite pelo servidor. Sem prova de que todos os emissores pararam (inclusive rotinas em segundo plano e todas as réplicas), **pare**.
3. **Esvaziar a fila com a versão antiga.** Repita o passo 1 até `saida`, `fila`, `fila_agendada` e recebidos não tratados zerarem. Espere os envios em curso terminarem.
4. **Condições de parada** (qualquer uma impede a limpeza; use a conversão retomável dos pedidos antigos):
   - sobrou pedido a processar depois do prazo combinado;
   - houve falha de entrega com aceite incerto na versão antiga;
   - existe mensagem morta que precisa ser reapresentada;
   - não se comprovou a pausa de todos os emissores;
   - as colunas ou o tipo não batem com o esperado.
5. **Parar a versão antiga** (réplicas em zero).
6. **Ensaiar a limpeza.** Rode `02-limpar.sql` sem `confirmar`: ele abre a transação, confere as contagens e termina em `ROLLBACK`. Leia as contagens.
7. **Confirmar a limpeza.** Com a ordem do líder técnico, rode `02-limpar.sql -v confirmar=1`. As linhas "depois" devem estar zeradas.
8. **Subir a versão nova.** O job de migration (`ApplyAndExit`) cria `plataforma.pedidos_de_email`; depois sobem os pods novos. Os prazos ficam em `Email:Entrega` (valores padrão aprovados em 14/12/2026).
9. **Reabrir a entrada** e enviar um aviso de teste em HML (Mailpit/relay): o e-mail chega uma vez e o pedido fica `Aceito` sem conteúdo.
10. **Conferir depois.** Repita a consulta 1 do passo 1: as contagens do tipo antigo são zero (fora o marcador `Handled` de recebidos, com corpo vazio).

## O que fica de fora

- Cópias de segurança, histórico de transações (WAL) e registros técnicos anteriores seguem a retenção do ambiente; tratar com a proteção de dados e a infraestrutura.
- A expiração das mensagens mortas é a issue api#3768.
