---
status: "accepted"
date: "2026-12-05"
decision-makers:
  - "Tech Lead"
---

# ADR-0187: Cada convocação tem a própria habilitação

## Contexto e enunciado do problema

O UNI-REQ-0552 exige o envio do formulário de habilitação em cada chamada. O UNI-REQ-0625 permite convocar novamente a mesma inscrição em outra modalidade, conforme os itens 9.5, 9.6 e 9.14 do Edital 50/2026. A [ADR-0141](0141-respostas-da-inscricao-em-tabela.md) admite um só preenchimento por inscrição, formulário e recurso, com a versão do primeiro envio.

## Opções consideradas

- Abrir a habilitação por evento: a abertura é uma ação da pessoa candidata.
- Calcular a modalidade como resposta da inscrição: perderia a modalidade da convocação anterior.
- Guardar respostas e documentos por convocação: dificultaria o aproveitamento do que continua válido.
- Exigir unicidade por inscrição e modalidade: impediria nova convocação na mesma modalidade.
- Vincular o preenchimento à convocação, mantendo respostas e documentos vigentes por inscrição.

## Resultado da decisão

Cada convocação tem sua própria habilitação. Esta decisão emenda a [ADR-0141](0141-respostas-da-inscricao-em-tabela.md) quanto à unicidade e à versão do preenchimento de formulário de fase organizada em chamadas.

- A convocação guarda o grupo de origem da pessoa: oferta de curso e modalidade, com código e nome. A cópia é feita na criação e nunca muda; no remanejamento vale o grupo de origem (UNI-REQ-0147).
- Cada inscrição tem no máximo uma convocação ativa em cada chamada, garantida por índice único no banco. A convocação é criada somente pela chamada.
- O preenchimento de formulário de fase organizada em chamadas é ligado à convocação e guarda cópia da modalidade e da versão da chamada, conforme as [ADRs 0061](0061-referencia-cross-modulo-via-snapshot-copy.md) e [0075](0075-snapshot-do-ato-resolvido-no-instante.md). A versão não muda enquanto o preenchimento for rascunho. A unicidade do preenchimento passa a incluir a convocação.
- O valor vigente por dado e o documento vigente por exigência continuam por inscrição. A nova convocação pede só o que muda, aproveita documento válido e mantém a aprovação anterior. Durante o período da chamada, a pessoa pode alterar resposta já enviada; o que mudou volta à análise. Termo já aceito é aceito novamente na nova convocação.
- A Seleção lê a convocação por leitor do módulo Ingresso, sem evento e sem chave estrangeira entre os módulos, conforme as [ADRs 0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md) e [0056](0056-modulo-configuracao-e-read-side-via-reader.md).

## Consequências

A análise da habilitação por convocação refere a convocação e o arquivo analisado. O comprovante de envio guarda a modalidade e a versão da chamada. Formulários de outras fases não mudam.

A alteração do banco usa migration nova. A tabela de convocações está vazia, pois nenhum código grava convocações; essa condição deve ser garantida antes da migration, sem inventar modalidade para registros existentes.
