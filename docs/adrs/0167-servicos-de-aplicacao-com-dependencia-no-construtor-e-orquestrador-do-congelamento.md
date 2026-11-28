---
status: "accepted"
date: "2026-11-13"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Equipe de desenvolvimento do Uni+"
---

# ADR-0167: Serviços de aplicação com dependência no construtor e orquestrador único do congelamento da versão

## Contexto e enunciado do problema

As operações que congelam uma versão de configuração (publicação, retificação de uma vez e fechamento da sessão editorial) recebem mais de vinte dependências no handler e as repassam, como argumento, a auxiliares estáticos. A ordem das recusas se repete nos três handlers, e a consulta de conformidade repete as leituras do catálogo e do calendário. Os limites medidos pelo analisador (ADR-0161) não cabem sem mudar onde a dependência vive, e agrupar dependências num objeto só para caber na métrica é proibido.

## Drivers da decisão

- Parâmetros e linhas medidos pelo analisador, sem supressão (ADR-0160, ADR-0161).
- Codegen do Wolverine sob `NotAllowed`, sem service location nova (ADR-0098).
- Uma só ordem de recusas para as três operações (ADR-0125).
- Transação e trava do agregado no handler (ADR-0004, ADR-0110).

## Opções consideradas

- **Serviços públicos `Scoped` e orquestrador do congelamento.** Prós: sem service location, uma só ordem de recusas. Contras: mais tipos públicos na Application.
- **Serviços internos resolvidos por service location.** Prós: não amplia a superfície pública. Contras: contraria a ADR-0098 e depende de opt-in por tipo.
- **Objeto que agrupa as dependências.** Prós: poucas mudanças. Contras: só desloca a contagem de parâmetros e esconde a responsabilidade.
- **Manter os estáticos e só dividir os handlers.** Prós: diff menor. Contras: a soma das dependências volta ao handler.

## Resultado da decisão

**Escolhida:** "serviços públicos construídos pelo codegen e orquestrador único", porque reduz as dependências do handler sem service location e sem agrupamento artificial.

1. Dependência de infraestrutura fica no construtor de um serviço de aplicação público e selado, registrado como `Scoped`. Espera-se que o codegen o construa inline, sem opt-in de service location, o que a guarda de service location do host confirma.
2. No que esta decisão altera, auxiliar estático só permanece quando não tem dependência; quem lê porta passa a ser serviço. Os estáticos que recebem porta e não são alterados por esta decisão ficam para uma issue própria, e a decisão não os declara conformes.
3. `record` só para dado com significado de domínio, como a origem do congelamento (primeira publicação ou retificação sobre uma base). Nunca para agrupar dependências.
4. Um orquestrador único concentra a ordem das recusas e o descarte do rastreamento na recusa. O handler carrega o agregado com trava, confere o que precede a base e escolhe a transição do agregado.

## Consequências

### Positivas

- Ordem das recusas num lugar só; a diferença entre as operações é dado, não ramificação.
- Handlers e consulta dentro dos limites, sem supressão.
- A versão vigente é lida uma vez por retificação.

### Negativas

- A Application expõe mais tipos públicos.
- Os testes montam serviços por um construtor de teste.
- As guardas de arquitetura que liam texto viram regras de dependência; as de ordem e de contagem passam a ser provadas por comportamento.

### Neutras

- A ordem e a forma das recusas (`Failure` ou lote de validação) permanecem as de cada operação; a diferença entre elas vem do dado da origem, e não de ramificação por tipo de operação.

## Confirmação

- Guarda de service location do host sob `NotAllowed`.
- Regras de arquitetura: o handler depende do orquestrador; só a conferência do congelamento antecipa as conferências; só a gravação apaga o rascunho.
- Analisador sem aviso de parâmetros nem de linhas.

## Mais informações

- [ADR-0004](0004-outbox-transacional-via-wolverine.md), [ADR-0098](0098-politica-de-service-location-do-codegen-wolverine.md), [ADR-0110](0110-retificacao-como-sessao-editorial.md), [ADR-0125](0125-dominio-fonte-unica-validacao-sem-fluentvalidation-duplicado.md), [ADR-0160](0160-supressao-de-aviso-do-analisador-proibida.md), [ADR-0161](0161-metricas-medidas-pelos-analisadores.md).

## Emenda 1 (2026-11-16) — ciclo novo do preliminar publicado na retificação

A retificação que muda a regra ou os dados de entrada de um resultado preliminar já publicado exige novo preliminar, em novo ciclo, antes do definitivo (UNI-REQ-0157, UNI-REQ-0282). O sistema não sabe o que é dado de entrada de cada tipo de ato, então a conferência combina um piso calculado e uma declaração explícita.

O domínio projeta o que entra no preliminar no tipo `EntradaDoPreliminar`, um valor de igualdade por sequência de linhas canônicas, que `FaseCronograma` e `EtapaProcesso` produzem. O preliminar publicado, com o ciclo ainda aberto (nenhum definitivo que o fecha foi publicado), entra no piso quando o lugar dele (a fase ou a etapa que o declara) mudou a entrada, ou quando mudou uma fase de momento anterior ao da fase dele, medido por `MomentoDaFase`. O bloco da retificação declara os ciclos novos, ao menos o piso, e pode declarar mais. O lugar ausente do cronograma novo não conta no piso, porque a saída é recusa do ciclo recursal aberto. A conferência acumula as recusas (ADR-0125): primeiro o piso não declarado (`Retificacao.CicloNovoNaoDeclarado`) e depois o declarado sem preliminar publicado e aberto (`Retificacao.CicloNovoDeItemSemPreliminarAberto`), o primeiro grupo em ordem do código do tipo de ato e da identidade do item, e o segundo em ordem da posição no pedido. A recusa do ciclo declarado sem preliminar aberto aponta `ciclosNovos[i]`, pela posição no pedido, e a do ciclo não declarado sai sem campo, em ordem do código do tipo de ato ([ADR-0023](0023-wire-formato-erro-rfc-9457.md), emendas de 26/11 e 27/11/2026).

A classificação do que entra e do que não entra vive no código da entidade, e a salvaguarda é um teste: toda propriedade pública de `FaseCronograma` e de `EtapaProcesso` precisa estar classificada, com o motivo, e a que entra precisa ter variação que prove a mudança da entrada. A propriedade nova não classificada reprova o build, e na dúvida ela entra.

**Consequências.** A mudança de dado de entrada não escapa do novo ciclo por esquecimento de campo. O piso pode ficar abaixo do que o ato realmente usa, e a declaração acima do piso cobre o que o cálculo não vê. Cada código novo tem página no portal de desenvolvedores.

## Emenda 2 (2026-11-16) — recusa do congelamento em lote

O orquestrador acumula as recusas das etapas em ordem fixa: conferência do estado da transição, ato e documento no mesmo instante, conferência da configuração ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)), conferência da operação e só então montagem, transição e gravação. A recusa devolve todas as causas independentes numa só resposta 422, com o erro principal igual à primeira causa e a lista `errors[]` conforme a [ADR-0023](0023-wire-formato-erro-rfc-9457.md) (emenda de 17/11/2026), e uma etapa só deixa de rodar quando lê dado que a anterior recusou. A montagem do congelamento deixa de ser assíncrona e deixa de recusar, porque tudo o que ela lê já foi conferido.

**Consequências.** O cliente recebe todas as causas numa só resposta. Cada código de erro continua o mesmo, mas a primeira causa de um processo com mais de uma recusa pode mudar, porque a ordem dos assuntos é única ([ADR-0174](0174-conferencia-unica-da-configuracao-do-processo-com-todas-as-causas.md)); cada mudança tem teste que a registra. A mensagem de conformidade pendente ganha ponto final.

## Emenda 3 (2026-11-25) — serviço registrado chega pronto ao consumidor

Serviços de aplicação montavam com `new` outros serviços já registrados. Para isso, recebiam portas que só repassavam e repetiam a lista de dependências do serviço montado.

Quem precisa de um serviço registrado o recebe pronto, pelo construtor ou pelo parâmetro do tratador estático. Nenhum tipo de produção de Application, Infrastructure ou API da Seleção constrói com `new` um serviço registrado pela Application ou pela Infrastructure. Validadores do FluentValidation ficam fora da regra, pois compor um validador filho é o uso normal da biblioteca. Auxiliar estático continua só quando não tem dependência.

A regra de arquitetura em [`ServicosRecebidosPeloConstrutorTests.cs`](../../tests/Unifesspa.UniPlus.Selecao.ArchTests/ServicosRecebidosPeloConstrutorTests.cs) obtém a lista de serviços do contêiner montado pelo registro e usa uma contraprova compilada que inclui método assíncrono.

**Consequências.** Mudar a dependência de um serviço altera um lugar só. Os testes compõem os serviços reais pelo construtor público.
