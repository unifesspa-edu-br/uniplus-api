# Troca de versão da fila de e-mail

Objetivo: depois da troca de versão, nenhuma tabela da fila de mensagens guarda endereço, assunto ou texto de e-mail no formato antigo. A versão nova entrega só referências (ADR-0192).

**Esta troca de versão não usa a troca gradual de pods**: a versão antiga fica com zero réplicas antes de subir a nova. Um pod antigo descarta a mensagem nova; um pod novo trata a antiga. Confira a lista de pods, não apenas a configuração, e verifique se a sincronização do ArgoCD devolve réplicas antigas ou faz troca gradual.

**Nada deste roteiro roda na PRD sem ordem expressa do líder técnico, dada no terminal de quem executa.** No HML, a DEVOPS roda o roteiro inteiro como ensaio antes.

Pré-requisitos: imagem nova pronta e configuração da chave e da política no Vault aplicada pela uniplus-infra#878.

## Passos

1. **Conferir a chave e os pedidos antigos (ADR-0192).** Com a identidade da API no Vault da PRD, confirme que a chave `uniplus-email-aesgcm` cifra e decifra. Sem comprovação da aplicação da configuração e das duas operações, **pare**. Rode `01-conferir-antes.sql` em modo somente leitura. Anote o `message_type` do pedido antigo (nome termina em `EnviarEmail`), as contagens por tabela e as situações dos recebidos. Confirme que as colunas existem com os nomes usados (resultado 3).
2. **Aplicar a migration (ADR-0127 e ADR-0192).** Execute o job com `UniPlus:Migrations:Mode=ApplyAndExit` e confirme sua conclusão com código zero e a criação de `plataforma.pedidos_de_email`. Mantenha a versão antiga ligada até conhecer o resultado. Se o job falhar ou não houver confirmação de sucesso, **pare**.
3. **Pausar os emissores e esvaziar a fila (ADR-0192).** Com ordem expressa do líder técnico, impeça novos pedidos de e-mail pelas operações que enviam aviso, inclusive rotinas em segundo plano e todas as réplicas. Mantenha a versão antiga ligada para processar o que já está na fila. Repita a consulta do passo 1 até `saida`, `fila`, `fila_agendada` e recebidos não tratados zerarem; espere os envios em curso terminarem. Registre as contagens por tentativa disponíveis no resultado 4 e apresente ao líder técnico a contagem de pedidos antigos sem conclusão. Nas filas, `NULL` significa tentativa indisponível, não zero. A consulta não extrai as finalidades dos pedidos pendentes: o corpo tem formato binário. Se houver qualquer pedido pendente, **pare**; não há procedimento validado neste roteiro para conferir todas as finalidades contra o catálogo da versão nova ou relacionar cada pedido à sua referência. Com zero pendentes, a lista de finalidades pendentes está vazia. A fila vazia, sozinha, não comprova ausência de aceite incerto; decida com o líder técnico como tratar esses pedidos antes de prosseguir.
4. **Parar a versão antiga (ADR-0127 e ADR-0192).** Depois do sucesso do job, da pausa comprovada e do esvaziamento, coloque as réplicas antigas em zero e confira na lista de pods que nenhuma permanece. Antes de limpar, confira as condições de parada abaixo.
5. **Limpar o conteúdo antigo (ADR-0192).** Somente com ordem expressa do líder técnico, rode `02-limpar.sql` sem `confirmar`: ele abre a transação, confere as contagens e termina em `ROLLBACK`. Leia as contagens. Para efetivar a limpeza autorizada, rode `02-limpar.sql -v confirmar=1`; as linhas “depois” devem estar zeradas. Rode o arquivo sozinho, por `-f` ou pela entrada redirecionada, nunca colado numa sessão interativa, e sem `-1`/`--single-transaction`, porque ele abre e encerra a própria transação. Logo depois de cada execução, confira o código de saída (`echo $?`): `0` é o único que permite seguir; qualquer outro é parada. O script termina com código `3` quando ainda há pedido a processar ou quando a opção `ON_ERROR_STOP` não está ligada (`-v ON_ERROR_STOP=1`), e nos dois casos nenhuma linha muda. Não encadeie o comando com `|`: o código que aparece pode não ser o do `psql`. Se houver condição de parada, não execute a limpeza.
6. **Subir e conferir a versão nova com a entrada fechada (ADR-0127 e ADR-0192).** Antes de subir os consumidores, repita as consultas do passo 1. Se houver pedido antigo pendente, **pare** e decida com o líder técnico: a versão nova converte sozinha o pedido antigo que estiver na fila de envio (ADR-0192, Emenda 2), mas as finalidades e as referências não podem ser todas conferidas com as consultas desta pasta, e o pedido com tentativa anterior vira aceite incerto e não é reenviado. Com as contagens pendentes zeradas, suba os pods com `UniPlus:Migrations:Mode=Skip`, mantendo a pausa dos emissores. Confirme que a versão está pronta e repita as consultas: as contagens do tipo antigo devem continuar zeradas, exceto recebidos tratados. Confira que `recebidos_com_corpo` zera após a limpeza padrão do Wolverine. Se necessário, com ordem expressa do líder técnico, execute somente o trecho de `02-limpar.sql` que esvazia o corpo dos recebidos tratados e confira novamente. Se a conferência falhar, **pare**.
7. **Reabrir a entrada (ADR-0192).** Após as conferências e com ordem expressa do líder técnico, retome os emissores. Em HML, envie um aviso de teste pelo Mailpit ou relay e confira que o e-mail chega uma vez e o pedido fica `Aceito` sem conteúdo.

## Condições de parada

Qualquer condição abaixo impede a limpeza; consulte o líder técnico antes de prosseguir:

- sobrou pedido a processar;
- a versão antiga não ficou com zero réplicas;
- há mensagem antiga com tentativa anterior: ela virará aceite incerto e não será reenviada; decida com o líder técnico antes;
- houve falha de entrega com aceite incerto na versão antiga;
- existe mensagem morta que precisa ser reapresentada;
- não se comprovou a pausa de todos os emissores;
- as colunas ou o tipo não batem com o esperado;
- não foi esclarecido o destino de falhas ao ler a mensagem antes do tratador, incluindo o risco de conteúdo antigo nas mensagens mortas.

## O que fica de fora

- Cópias de segurança, histórico de transações (WAL) e registros técnicos anteriores seguem a retenção do ambiente; tratar com a proteção de dados e a infraestrutura.
- A expiração das mensagens mortas é a issue api#3768.
