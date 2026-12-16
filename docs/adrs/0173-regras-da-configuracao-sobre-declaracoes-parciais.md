---
status: "proposed"
date: "2026-11-16"
decision-makers:
  - "Tech Lead"
consulted: []
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0173: Regras da configuração avaliadas sobre declarações parciais

## Contexto e enunciado do problema

As regras de cronograma, de etapas, de tipos de ato e de bancas eram avaliadas por conferências que liam as entidades do agregado e devolviam a primeira causa. Algumas regras de declaração eram reconferidas na publicação, e a restauração tinha cópias próprias das regras de estrutura do cronograma. O diagnóstico da configuração precisa de todas as causas de uma vez, inclusive quando parte da declaração é recusada, como pede a [ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md).

## Drivers da decisão

- Uma regra deve viver num lugar só: gravação, publicação e restauração a avaliam pelo mesmo predicado e com o mesmo texto.
- O diagnóstico deve acumular as causas independentes entre si.
- Os tipos da fase e os da etapa não devem depender uns dos outros.

## Opções consideradas

- Manter as conferências lendo as entidades e acrescentar as regras novas ao lado.
- Avaliar as regras sobre declarações conferidas, e as conferências delegarem a elas.

## Resultado da decisão

**Escolhida:** "Avaliar as regras sobre declarações conferidas, e as conferências delegarem a elas", porque é a única forma de manter cada regra num lugar só e de acumular as causas.

1. Cada fase e cada etapa é interpretada como declaração conferida: os dados declarados, normalizados, e as recusas da própria declaração, pelos mesmos predicados da entidade. A entidade também produz a sua declaração. A configuração completa só se constrói sem recusas nem causas.
2. As regras se dividem em assuntos, e cada assunto é um grupo de regras: declaração, conjunto (gravação e publicação) e completude (só publicação), com códigos que não se repetem entre eles. Cada regra, com predicado, código e texto, vive num lugar só. As conferências a chamam e a conferência da configuração as acumula ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)).
3. As causas independentes se acumulam por assunto e depois por posição de entrada. Uma regra deixa de avaliar uma unidade só quando lê o valor de um dado que a declaração recusou. Um item do painel de conformidade que não pôde verificar uma unidade fica pendente, nunca aprovado por omissão.
4. As declarações guardam valores, e não entidades. Fase e etapa só se conhecem por valores comuns, e as regras que relacionam as duas ficam num lugar próprio.
5. O modo de avaliação da etapa (nota numérica, conceito categórico, nota do ENEM ou nenhum) é decidido num ponto único, e só quando os dados que o decidem foram aceitos.

## Consequências

### Positivas

- O diagnóstico de um rascunho mostra todas as causas independentes.
- As conferências e a restauração não repetem as regras de cronograma e de etapas.
- A conferência da isenção cobre todas as fases que a coletam.

### Negativas

- Algumas primeiras causas mudam de ordem, e cada mudança tem teste que a registra.

### Neutras

- A restauração não tem regra própria para a etapa sem fase: ela confere só a integridade do que restaura, e a etapa sem fase é completude, recusada no congelamento ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)).
- A conferência por acumulação no lugar das cadeias de primeira causa é a da [ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md).

## Confirmação

Testes de arquitetura garantem que os tipos da fase e os da etapa não dependem uns dos outros. Testes de unidade fixam a ordem das causas e a sequência do painel de conformidade.

## Prós e contras das opções

### Manter as conferências lendo as entidades

- Bom, porque não altera as conferências.
- Ruim, porque duplica regra e diverge entre gravação, publicação e restauração.

### Avaliar sobre declarações conferidas

- Bom, porque cada regra tem um lugar e as causas se acumulam.
- Ruim, porque muda a primeira causa de alguns estados.

## Mais informações

- [ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md): domínio como fonte única das regras e acúmulo de causas.

## Emenda (2026-12-13) — referência a banca

A existência e o alcance da banca citada são diagnóstico no documento editável e no processo em rascunho, inclusive ao cadastrá-lo a partir da importação. Na publicação e na retificação, são conferidos em conjunto, na ordem de entrada. O formato 1 cita bancas por chave local.

A recusa de código de catálogo inexistente no cadastro segue a regra vigente. A retificação é um envio único, com a mesma conferência em conjunto e a mesma gravação da publicação, sem rascunho de retificação. O alcance da retificação segue a ADR-0175, Emenda 3; quando ela incluir bancas, usa o mesmo plano de identidades das bancas, sob a trava do processo e o `If-Match` vigentes, antes de congelar. A conferência lê a chave declarada; uma declaração recusada interrompe apenas as verificações que dela dependem, preservando as causas independentes.

## Emenda (2026-12-16) — item pendente nomeia a fase ou etapa recusada

O item da conformidade que fica pendente porque a leitura do documento recusou uma fase ou uma etapa continua pendente e passa a dizer qual parte foi recusada, no painel do rascunho, na publicação e na retificação. A mensagem termina com `(fases com declaração recusada: …)` e `(etapas com declaração recusada: …)`, fases antes de etapas, cada parte entre aspas duplas pelo nome lido. Quando o nome não foi lido, a parte é citada pela posição, contada de 1, na lista do documento (`fase na posição 3 da lista de fases do documento`); quando a lista inteira foi recusada, a mensagem diz `lista de fases do documento` ou `lista de etapas do documento`. O nome sai sem caracteres invisíveis e com tamanho limitado, como já saía nos itens das etapas; a mensagem não repete outro texto digitado, valor recusado nem identificador. O item pendente por defeito próprio, sem parte recusada, não ganha o texto. O texto é montado em um só lugar. Partes recusadas que não são fase nem etapa seguem sem citação, na uniplus-api#3847.

## Emenda (2026-12-16) — item do painel e a fase ou etapa recusada por inteiro

A emenda anterior fez o item pendente por parte recusada citar a parte. Restavam itens que conferem cada fase, cada etapa ou o conjunto delas e saíam conformes, ou reprovavam por causa que não foi conferida, quando a leitura recusava uma fase ou etapa por inteiro, porque essa parte fica fora das fases e etapas aceitas.

1. O item cuja regra confere cada fase, cada etapa ou o conjunto delas fica pendente e cita a fase ou etapa recusada por inteiro, pela citação da emenda anterior. A regra continua julgando as partes aceitas, e a decisão delas não muda.
2. A regra que conclui pela ausência («nenhuma etapa compõe a nota», «fase que agrupa etapas sem etapa que aconteça nela») fica suspensa quando a leitura recusou etapa por inteiro. Os itens que dependem dessa conclusão citam a etapa quando a suspensão tirou uma conclusão; o item das etapas em conjunto cita a etapa recusada sempre que ela existe, porque a nota dela não foi conferida.
3. A primeira fase depois da importação continua sem julgar quando há fase recusada. O item passa a citar a fase só quando esse corte escondeu uma recusa; com primeira fase válida, o item segue conforme e sem citação.
4. Os itens de declaração das fases e das etapas não ganham o texto: a fase ou etapa recusada por inteiro já é item próprio, com a causa.

Nenhum código de erro novo. Duas causas deixam de sair quando há etapa recusada, só no diagnóstico do documento. O item 4 preserva a regra de que o painel e a conferência concordam.
