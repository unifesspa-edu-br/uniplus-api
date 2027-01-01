---
status: "accepted"
date: "2026-12-08"
decision-makers:
  - "Tech Lead (CTIC)"
---

# ADR-0189: O pedido abandonado só é tratado como cancelamento pelo cliente quando há prova; na dúvida, é erro

## Contexto e enunciado do problema

Quando a pessoa fecha a página, troca de tela ou perde a conexão no meio de um pedido, o servidor recebe o aviso de que o pedido foi abortado, e as operações em andamento param com `OperationCanceledException`. O `GlobalExceptionMiddleware` tratava essa exceção como qualquer outra: respondia 500 e registrava Error. Isso foi visto em produção e em homologação. Pedidos abandonados apareciam no log como falhas do sistema, misturados às falhas reais.

O mesmo tipo de exceção, porém, não vem só do cliente. Ele aparece quando vence um prazo interno (de uma chamada a outro serviço ou da gravação da auditoria), quando a aplicação está sendo desligada e em falhas de conexão que as bibliotecas relatam como cancelamento. Tratar todos esses casos como abandono esconderia erro de verdade.

A [ADR-0023](0023-wire-formato-erro-rfc-9457.md) manda toda resposta 4xx ou 5xx levar corpo `application/problem+json`. No pedido abandonado, não há quem receba esse corpo.

## Drivers da decisão

- O registro Error deve mostrar falha do sistema, não pedido abandonado pela pessoa.
- Nenhum erro real pode ser escondido. Sem prova de que o cancelamento veio do cliente, é erro (decisão do líder técnico de 08/12/2026).
- A prova vem do próprio pedido, nunca do número do status nem do texto da exceção.
- Nenhum dado pessoal no registro ([ADR-0011](0011-mascaramento-de-cpf-em-logs.md)).

## Opções consideradas

- A. Cancelamento pelo cliente só quando três condições valem juntas; fora delas, erro.
- B. Toda `OperationCanceledException` com o pedido abortado é cancelamento pelo cliente.
- C. Manter como está: todo cancelamento é 500 com Error.

## Resultado da decisão

**Escolhida:** "A", porque separa o abandono do erro sem tirar do Error nenhum caso cuja causa não se prova. A regra é: **na dúvida, é erro**.

### Quando é cancelamento pelo cliente

<!-- Cláusula alterada pela Emenda 1 (2027-01-01), no fim deste documento: a condição 3 passa a aceitar também o corpo do pedido que não chegou inteiro. -->

É cancelamento pelo cliente só quando as três condições valem juntas:

1. o pedido foi abortado: o sinal de cancelamento do próprio pedido (`HttpContext.RequestAborted`) foi acionado;
2. a aplicação não está em desligamento;
3. a exceção que chegou ao tratamento é uma `OperationCanceledException` e traz o sinal de cancelamento do próprio pedido. Vale só a exceção que chegou, a de fora, nunca uma que ela envolva.

O sinal do pedido é guardado no início do pedido, antes das demais etapas do tratamento, e a comparação usa esse sinal guardado, que não se lê de novo depois da falha.

Nesse caso:

- se a resposta ainda não começou, ela sai sem corpo; se já começou, o status e o corpo enviados permanecem;
- o status é 499 se a resposta ainda não começou a ser enviada; se já começou, o status já enviado fica como está;
- o pedido é registrado em Information como cancelado pelo cliente; se o status já enviado for 5xx, o registro do pedido é Error;
- o registro Error que outra parte do sistema emitir pela mesma causa, no mesmo pedido, é descartado do log. O registro Fatal nunca é descartado.

Quando uma operação interna sabe que parou porque o pedido foi cancelado, ela relança o cancelamento com o sinal do pedido. É o caso da gravação da auditoria de acesso, que separa o próprio prazo do cancelamento do pedido. Fora disso, nada é reclassificado.

### O que continua erro

Tudo o que não cumpre as três condições segue o tratamento de sempre, com o status, o corpo ProblemDetails e o nível de registro próprios de cada caso (413 é Warning):

- prazo interno vencido, seja de um sinal ligado ao do pedido, seja de um sinal próprio da operação;
- cancelamento que não traz sinal nenhum (sinal vazio);
- `IOException` e exceções de conexão que não trazem o sinal do pedido;
- exceção que envolve um cancelamento;
- falha de banco;
- falha ou prazo vencido da gravação da auditoria de acesso, que continua respondendo 503 ([ADR-0153](0153-projecao-por-protecao.md));
- 413 e as demais traduções de exceção já conhecidas;
- qualquer cancelamento durante o desligamento da aplicação.

O número 499 não decide nada no registro. Decide a classificação acima, feita uma vez no tratamento da exceção.

### Emenda à ADR-0023

A regra de que toda resposta 4xx ou 5xx leva corpo `application/problem+json` tem uma exceção: o pedido cancelado pelo cliente, nas três condições desta ADR, sai sem corpo se a resposta ainda não começou; caso contrário, o status e o corpo enviados permanecem.

## Consequências

### Positivas

- O pedido abandonado antes do início da resposta deixa de aparecer como 500 com Error; um 5xx já enviado continua registrado em Error.
- Nenhum caso de causa duvidosa sai do Error: prazo interno, falha de conexão, banco, auditoria e desligamento continuam visíveis.

### Negativas

- Alguns abandonos continuam aparecendo como erro: quando a biblioteca relata o abandono sem o sinal do pedido, dentro de outra exceção ou com sinal vazio, e quando acontecem durante o desligamento.
- No cancelamento pelo cliente, o aviso de falha ("Falhou") e o rastro que o Wolverine registra da mensagem cancelada podem continuar no log. Só o registro Error pela mesma causa é descartado.
- O status 499 sozinho não prova a causa, porque o Kestrel também o atribui a pedidos abortados. Quem investiga lê o registro de cancelamento pelo cliente, não o número.

### Neutras

- Sem corpo, o cliente que abandonou o pedido não perde nada, porque não lê a resposta.

## Confirmação

1. Testes de unidade da classificação: cada uma das três condições e cada caso da lista do que continua erro.
2. Teste de integração do host com uma leitura real do banco cancelada pelo cliente: sem 500, sem registro Error.
3. Testes das origens do Portal confirmam que, com a política de resiliência real, a exceção traz o sinal do pedido.

## Prós e contras das opções

### A. Três condições; fora delas, erro

- Bom, porque tira do Error só o abandono provado.
- Ruim, porque parte dos abandonos continua aparecendo como erro.

### B. Todo cancelamento com o pedido abortado

- Bom, porque tira mais abandonos do Error.
- Ruim, porque esconde como abandono o prazo interno vencido, a falha de conexão e o desligamento que coincidem com um pedido abortado.

### C. Manter como está

- Bom, porque nada se esconde.
- Ruim, porque o Error mistura abandono e falha real, e a falha real fica difícil de achar.

## Mais informações

- [ADR-0023](0023-wire-formato-erro-rfc-9457.md): formato da resposta de erro, emendada por esta ADR no corpo do pedido cancelado pelo cliente.
- [ADR-0011](0011-mascaramento-de-cpf-em-logs.md): nenhum dado pessoal em registro.
- [ADR-0018](0018-opentelemetry-para-instrumentacao-do-backend.md): instrumentação e rastreamento.
- [ADR-0003](0003-wolverine-como-backbone-cqrs.md): Wolverine, que registra a mensagem cancelada.
- [ADR-0153](0153-projecao-por-protecao.md): a falha da gravação da auditoria de acesso responde 503.

## Emenda 1 (2027-01-01) — o corpo do pedido que o cliente interrompeu

**Contexto.** Quando o cliente abandona o envio, a leitura do corpo falha com `BadHttpRequestException`, e não com `OperationCanceledException`. O pedido saía como 500, com registro Error, embora nada tivesse falhado no sistema.

**Decisão.** A condição 3 passa a aceitar também a `BadHttpRequestException` de status 400 que chega ao tratamento. As condições 1 e 2 continuam exigidas: o sinal do próprio pedido foi acionado e a aplicação não está em desligamento. O texto da exceção não é lido.

O servidor pode lançar essa exceção antes de acionar o sinal. Por isso, quando o pedido declara o tamanho do corpo, o tratamento espera o próprio sinal, por no máximo 5 segundos. Se ele não vier, é erro. Quando o pedido não declara o tamanho, não há espera, porque o corpo malformado de um cliente conectado falha do mesmo modo: só vale o sinal já acionado.

O resultado é o do cancelamento já reconhecido: 499 sem corpo, se a resposta não começou, e registro Information. O corpo acima do limite continua 413, e as demais falhas de leitura e as demais exceções não mudam.

**Consequências.**

- Positiva: o envio abandonado deixa de aparecer como falha do sistema no registro e na métrica.
- Negativa: o corpo enviado em partes e interrompido pode continuar como erro, se o sinal ainda não tiver chegado.
- Negativa: o corpo em partes malformado de um cliente que já saiu aparece como cancelado.

**Confirmação.** Testes de unidade de cada condição e das duas ordens entre a exceção e o sinal. Testes com servidor real do corpo interrompido e do corpo malformado de cliente conectado, com conferência do registro e do status na métrica.

**Referências.** [api#4404](https://github.com/unifesspa-edu-br/uniplus-api/issues/4404), [api#3632](https://github.com/unifesspa-edu-br/uniplus-api/issues/3632), [api#2197](https://github.com/unifesspa-edu-br/uniplus-api/issues/2197).
