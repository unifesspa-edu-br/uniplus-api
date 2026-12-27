---
status: "accepted"
date: "2026-12-22"
decision-makers:
  - "Tech Lead"
---

# ADR-0197: A Seleção recebe a manifestação de interesse na lista de espera

## Contexto e enunciado do problema

O item 7.3 dos Editais 50 e 51/2026 exige que quem não foi chamado na 1ª convocação confirme o interesse na lista de espera, no prazo divulgado em edital complementar, sob pena de perder o direito às vagas remanescentes. Cada processo declara se a confirmação é feita uma vez ou a cada chamada (UNI-REQ-0503). O módulo Ingresso registra a chamada e a convocação de quem foi chamado. A manifestação é de quem não foi, e o prazo dela é divulgado em edital próprio.

A confirmação não muda o curso indicado na inscrição e não depende do cálculo da classificação. Pode confirmar quem tem inscrição enviada e não cancelada. Quando o processo pede a confirmação uma só vez, quem já foi convocado não confirma. A equipe compara as confirmações com a lista de convocados publicada pelo número de inscrição.

## Drivers da decisão

- A pessoa precisa de um comprovante com data e hora, e a perda do direito torna esse registro uma prova.
- O prazo é definido depois da publicação do edital, chamada a chamada.
- A retificação posterior não pode mudar o que a pessoa leu na chamada em andamento (UNI-REQ-0345).

## Opções consideradas

- O módulo Ingresso receber a manifestação, junto da chamada.
- A Seleção receber a manifestação, com o prazo registrado pela equipe para cada chamada.

## Resultado da decisão

**Escolhida:** a Seleção recebe e guarda a manifestação, porque a inscrição, o titular e a configuração publicada já estão nela e a confirmação não depende de a chamada ter sido publicada pelo sistema.

- O prazo não faz parte da configuração do processo ([ADR-0109](0109-envelope-canonico-v2-do-congelamento.md), Emenda 10). Quem o registra, pelo número da chamada e separado da publicação dela, é a unidade responsável pela fase organizada em chamadas na versão publicada vigente ([ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md)). O prazo guarda a fase da chamada, e só a unidade dessa fase o altera e o consulta.
- A Seleção consulta as convocações pela interface de leitura do Ingresso ([ADR-0056](0056-modulos-comunicam-se-por-contracts-e-eventos.md)). A declaração que vale é a da versão guardada no prazo. Quando o processo pede a confirmação a cada chamada, quem já foi convocado pode confirmar, porque pode ter voltado a aguardar.
- O Ingresso lerá as confirmações, quando precisar delas, por uma interface de leitura da Seleção, sem evento e sem chave estrangeira entre os módulos ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)).
- A manifestação de cada chamada segue a versão da configuração vigente no primeiro registro do prazo, e a prorrogação a conserva. Essa versão vale só para a manifestação: a versão que rege a chamada e a habilitação continua fixada pelo Ingresso na publicação da chamada ([ADR-0187](0187-cada-convocacao-tem-a-propria-habilitacao.md)).
- Depois que o prazo começa, o início não muda e o fim só pode ser adiado. O adiamento é aceito também depois do encerramento, e a chamada volta a receber confirmações. O sistema só permite reabrir o prazo: usar ou não essa possibilidade, em cada caso, é decisão da unidade responsável pela fase. A regra de prorrogação dos formulários da habilitação (ADR-0187) não se aplica aqui.
- O prazo e a confirmação nunca são alterados nem apagados, e o banco recusa a tentativa ([ADR-0063](0063-entidades-forensics-isentas-de-soft-delete.md)). Mudar o prazo grava um registro novo, que aponta o anterior. A confirmação guarda o prazo em que foi feita.
- A lista da equipe não mostra inscrição cancelada, e a confirmação dela continua gravada.
- Cada inscrição tem no máximo uma confirmação por chamada. Quem repete o pedido recebe o comprovante já emitido, mesmo depois do prazo.

## Consequências

### Positivas

- A confirmação não depende de a chamada ter sido publicada pelo sistema.
- O histórico mostra cada prazo registrado, com autor e data.

### Negativas

- Só é possível registrar o prazo quando a versão publicada tem a fase organizada em chamadas. O processo publicado sem ela depende de retificação.
- A recusa só alcança a convocação publicada pelo sistema. A confirmação gravada no mesmo instante da publicação da chamada permanece e não dá direito a quem foi convocado.
- A inscrição eliminada ainda é aceita, sem efeito na lista de espera, até o resultado da classificação ficar registrado.
- Um fim de prazo registrado com data além da certa não pode ser antecipado depois que o prazo começa.

### Neutras

- A exclusão da lista de quem não confirmou pertence à lista de espera e não é decidida aqui.

## Confirmação

Testes de unidade e de integração: pedido repetido antes e depois do fim do prazo; adiamento que conserva as confirmações e a versão; recusa de mudar o início ou antecipar o fim de um prazo iniciado; retificação entre o registro do prazo e a confirmação; recusa do banco a alterar ou apagar registro. E, sobre quem já foi convocado: recusa sem gravar quando a confirmação é pedida uma só vez, só com essa recusa mesmo fora do prazo; aceite quando é pedida a cada chamada; comprovante para quem confirmou antes de ser convocado; regra da versão guardada no prazo depois de retificação; situação na consulta; e, no banco, convocação ativa que recusa e convocação excluída que não impede.

## Prós e contras das opções

### Ingresso receber a manifestação

- Fica ao lado da chamada.
- Exigiria ler inscrição, titular e configuração de outro módulo, e o prazo só poderia ser registrado depois de a chamada ser publicada pelo sistema.
