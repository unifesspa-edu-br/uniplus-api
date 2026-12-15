# Troca de versão da fila de e-mail

Objetivo: depois da troca de versão, nenhuma tabela da fila de mensagens guarda endereço, assunto ou texto de e-mail no formato antigo. A versão nova entrega só referências (ADR-0192).

**Nada deste roteiro roda na PRD sem ordem expressa do líder técnico, dada no terminal de quem executa.** No HML, a DEVOPS roda o roteiro inteiro como ensaio antes.

Pré-requisitos: imagem nova pronta e configuração da chave e da política no Vault aplicada pela uniplus-infra#878.

## Passos

1. **Conferir a chave e os pedidos antigos (ADR-0192).** Com a identidade da API no Vault da PRD, confirme que a chave `uniplus-email-aesgcm` cifra e decifra. Sem comprovação da aplicação da configuração e das duas operações, **pare**. Rode `01-conferir-antes.sql` em modo somente leitura. Anote o `message_type` do pedido antigo (nome termina em `EnviarEmail`), as contagens por tabela e as situações dos recebidos. Confirme que as colunas existem com os nomes usados (resultado 3).
2. **Aplicar a migration (ADR-0127 e ADR-0192).** Execute o job com `UniPlus:Migrations:Mode=ApplyAndExit` e confirme sua conclusão com código zero e a criação de `plataforma.pedidos_de_email`. Mantenha a versão antiga ligada até conhecer o resultado. Se o job falhar ou não houver confirmação de sucesso, **pare**.
3. **Pausar os emissores e esvaziar a fila (ADR-0192).** Com ordem expressa do líder técnico, impeça novos pedidos de e-mail pelas operações que enviam aviso, inclusive rotinas em segundo plano e todas as réplicas. Mantenha a versão antiga ligada para processar o que já está na fila. Repita a consulta do passo 1 até `saida`, `fila`, `fila_agendada` e recebidos não tratados zerarem; espere os envios em curso terminarem. Registre a contagem de pedidos antigos sem conclusão, a partir das informações disponíveis, e apresente-a ao líder técnico. A fila vazia, sozinha, não comprova ausência de aceite incerto; decida com o líder técnico como tratar esses pedidos antes de prosseguir.
4. **Parar a versão antiga (ADR-0127 e ADR-0192).** Depois do sucesso do job, da pausa comprovada e do esvaziamento, coloque as réplicas antigas em zero. Antes de limpar, confira as condições de parada abaixo.
5. **Limpar o conteúdo antigo (ADR-0192).** Somente com ordem expressa do líder técnico, rode `02-limpar.sql` sem `confirmar`: ele abre a transação, confere as contagens e termina em `ROLLBACK`. Leia as contagens. Para efetivar a limpeza autorizada, rode `02-limpar.sql -v confirmar=1`; as linhas “depois” devem estar zeradas. Se houver condição de parada, não execute a limpeza.
6. **Subir e conferir a versão nova com a entrada fechada (ADR-0127 e ADR-0192).** Suba os pods com `UniPlus:Migrations:Mode=Skip`, mantendo a pausa dos emissores. Confirme que a versão está pronta e repita a consulta 1 do passo 1: as contagens do tipo antigo devem ser zero, fora o marcador `Handled` de recebidos, com corpo vazio. Se a conferência falhar, **pare**.
7. **Reabrir a entrada (ADR-0192).** Após as conferências e com ordem expressa do líder técnico, retome os emissores. Em HML, envie um aviso de teste pelo Mailpit ou relay e confira que o e-mail chega uma vez e o pedido fica `Aceito` sem conteúdo.

## Condições de parada

Qualquer condição abaixo impede a limpeza; use a conversão retomável dos pedidos antigos, conforme a ADR-0192:

- sobrou pedido a processar;
- houve falha de entrega com aceite incerto na versão antiga;
- existe mensagem morta que precisa ser reapresentada;
- não se comprovou a pausa de todos os emissores;
- as colunas ou o tipo não batem com o esperado.

## O que fica de fora

- Cópias de segurança, histórico de transações (WAL) e registros técnicos anteriores seguem a retenção do ambiente; tratar com a proteção de dados e a infraestrutura.
- A expiração das mensagens mortas é a issue api#3768.
