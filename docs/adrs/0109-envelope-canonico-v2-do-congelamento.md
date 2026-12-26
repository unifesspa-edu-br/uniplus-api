---
status: "accepted"
date: "2026-07-13"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "P.O. CEPS"
informed:
  - "Equipe Uni+"
---

# ADR-0109: Contrato do registro publicado no formato padrão do congelamento (v2)

## Contexto e enunciado do problema

O congelamento da configuração (RN08) materializa-se num único artefato: os **bytes padrão** de `VersaoConfiguracao.ConfiguracaoCongeladaCanonica`, dos quais o hash e o `jsonb` de consulta são derivados dentro da factory. Esses bytes são produzidos pelo canonicalizador, que monta um envelope de **17 chaves**. Sete delas são hoje o literal `{"status":"nao_construido"}`: `vagas`, `documentosExigidos`, `formulario`, `cascataRemanejamento`, `divulgacao`, `cronogramaFases` e `identidadesUnidade`.

**Todas as stories restantes da Feature #40 escrevem nesse envelope.** Sem um contrato fechado, cada uma responderia por conta própria a cinco perguntas que precisam ter **uma** resposta — e a segunda story re-litigaria a decisão da primeira. Só que o envelope é append-only: **o passado não se muta**. Uma resposta errada na primeira story não se corrige na segunda; ela fica congelada em documento com peso jurídico.

E há um agravante verificado: **o OpenAPI não protege o envelope.** `SnapshotVigenteDto.Configuracao` é declarado como `JsonNode`, e o schema gerado na baseline é literalmente `"JsonNode": {}` — um objeto livre. Um stub virando objeto rico, uma chave nova, uma troca de `null` explícito por omissão: **nada disso aparece no diff da baseline**. O envelope — a evidência que sustenta o resultado do certame perante mandado de segurança — era, até esta ADR, **o único contrato do repositório sem verificação de regressão**.

## Drivers da decisão

- **Reprodutibilidade.** A mesma configuração tem de produzir sempre os mesmos bytes. É o que permite provar, anos depois, o que valia quando o ato foi praticado.
- **O passado não se muta.** Versões já congeladas não são recalculadas. Qualquer decisão aqui vale para o futuro; o histórico permanece com os seus bytes, o seu hash e a sua `schema_version` originais.
- **Uma resposta, não seis.** Seis stories escrevem no envelope. O contrato precisa preceder todas.
- **Mudança visível.** Se o envelope muda, alguém tem de ver. Uma verificação que não falha não verifica.

## Resultado da decisão

Fecha-se o contrato do envelope em nove decisões (D1–D9) **antes** de qualquer story escrever nele, e o congelamento passa a ter verificação de regressão própria — golden fixtures byte a byte, com canários que provam que a verificação falha quando deve falhar.

### D1 — `schema_version` sobe a cada mudança de **forma**

Acrescentar chave **ou** um stub virar conteúdo real são mudanças de forma. Não há CHECK de `schema_version` no banco: o bump é livre e não pede migration. A versão corrente passa de `"1.0"` para **`"1.1"`**.

**Consequência:** dois envelopes estruturalmente diferentes nunca compartilham a mesma `schema_version` — inclusive dentro da mesma cadeia de versões de um certame, onde a versão 1 (pré-story) e a versão 2 (pós-story) legitimamente convivem.

### D2 — Golden fixtures são obrigatórias, uma por `schema_version`

A fixture compara **byte a byte**. Um teste de política falha o build quando a `schema_version` corrente não tem fixture correspondente — **bumpar sem congelar a forma nova é impossível**.

**Consequência:** o envelope ganha a conferência que o OpenAPI não dá. O teste informa o resultado obtido em caso de divergência e a aprovação é explícita; o diff da fixture entra no PR — a mudança do envelope fica **visível na revisão**, que é todo o ponto.

### D3 — A fixture normaliza ids gerados, e só isso

Guids v7 gerados pela entidade variam a cada execução: são identidade técnica, não conteúdo. A fixture os normaliza **declaradamente** e compara todo o resto byte a byte.

**Consequência:** a fixture é possível sem deixar de proteger o que é conteúdo. Três **canários** provam que ela protege de fato: acrescentar uma chave, trocar um stub por objeto, e substituir `null` explícito por omissão — os três **fazem a fixture falhar**. Sem os canários, uma fixture sempre-verde passaria pela verificação.

### D4 — `null` explícito é a forma padrão da ausência

`null` explícito é preservado — no envelope **e** nos campos de topo do hash de entidade. A **única** exceção é o interior do predicado (`PredicadoObrigatoriedade`), que é serializado com `CanonicalOptions` (`WhenWritingNull`) e portanto omite os seus opcionais.

O item 4 da ADR-0100 ("campo opcional sem valor é omitido") foi lido como regra geral. **Não é** — e nunca foi, nem no caminho de entidade: `HashCanonicalComputer.Compute` escreve `"portariaInternaCodigo": null` e `"vigenciaFim": null` no `JsonObject` de topo, e esses nulls **entram no hash**. `CanonicalOptions` governa a serialização do predicado, não a montagem do payload que o contém. A ADR-0100 recebe uma **emenda** que corrige a descrição.

**Consequência:** a emenda **descreve**, não altera. Nada nos bytes muda. `CanonicalOptions` permanece byte-idêntico — mexer nele, ou passar a omitir os nulls de topo, mudaria os hashes de `ObrigatoriedadeLegal` já gravados e quebraria a `UNIQUE (hash)` parcial e a trilha forense. Um teste congela o hash de uma regra de referência **por valor literal**, para que essa quebra não passe em silêncio. A escolha é coerente com o item 10 da própria ADR-0100 (todos os blocos no formato padrão estão presentes): se o bloco está sempre lá, o campo do bloco também está — com `null` quando não tem valor.

### D5 — A verificação de conformidade vale para **publicar e retificar**

`ProcessoSeletivo.PendenciaDeConformidade()` é a **fonte única** do checklist. As duas transições a consultam e recusam com o **mesmo** `DomainError`. Os handlers avaliam **antes** de canonicalizar.

**Consequência:** hoje só `Publicar` avaliava. Mas a retificação também abre uma `VersaoConfiguracao` append-only e vinculante — congelar configuração incompleta ali produz um documento irreparável, exatamente como na publicação. E a verificação precede a projeção para que um processo não conforme devolva o `DomainError` que o contrato HTTP promete, em vez de estourar em D8.

### D6 — O canonicalizador é uma **projeção pura**, com entrada única

`Canonicalizar(EntradaCanonicalizacao)` — um parâmetro. Sem repositório, sem `DbContext`, sem `TimeProvider`, sem `IServiceProvider`, sem `HttpClient`, e **não é assíncrono**. Travado por fitness test.

**Consequência:** dado que **não pertence ao agregado** — o catálogo de obrigatoriedades legais, o quadro de vagas — entra por um **campo novo no record de entrada**, montado pelo handler, que é quem tem os repositórios (ADR-0042). Injetar um repositório no canonicalizador seria a saída tentadora e errada: inverteria a dependência e quebraria a reprodutibilidade **em silêncio**. Acrescentar dado ao envelope também não pode significar mudar a assinatura da porta a cada story.

### D7 — Duas gramáticas de predicado, deliberadas e disjuntas

1. **Átomo DNF** — `{fato, operador, valor}` sobre o **rol de fatos do candidato**. É a gramática do gatilho da exigência documental e da condição de exibição do formulário. Elas são **a mesma coisa** e compartilham o mesmo value object.
2. **Predicado nomeado + args** — `{"predicado": "...", "args": {...}}` sobre o **estado do certame**. É a gramática da condição da cascata de remanejamento. Entra no envelope como **dado cru**, com validação de forma apenas: o rol de predicados nomeados é fechado, mas a avaliação dos predicados não ocorre nesta fatia.

**Consequência:** a pergunta "o gatilho do documento e a condição da cascata são a mesma gramática?" tem resposta — **não** —, e ela está registrada antes de as duas stories a responderem em separado.

### D8 — Um bloco **real** nunca emite `nao_construido`

O literal é reservado às 7 dimensões sem dono. Se uma dimensão é obrigatória, a sua ausência é **pendência de conformidade**, e a verificação (D5) recusa a transição antes de a canonicalização acontecer. Chegar à projeção sem ela é invariante quebrada — **falha alto**.

**Consequência:** antes, `atendimento` e `classificacao` tinham fallback para `nao_construido`. Um processo publicado sem classificação — o bloco que determina o resultado do certame — congelaria `{"status":"nao_construido"}` **em silêncio**, num documento juridicamente vinculante. Era o pior modo de falha possível do envelope.

### D9 — Arrays sem chave natural ordenam pela **chave de conteúdo**

Onde a coleção não tem chave de negócio (as regras de eliminação: cardinalidade múltipla, duas do mesmo código são válidas), a ordenação é pelos **bytes padrão do próprio item**.

**Consequência:** ordenar por `Id` (Guid v7) era determinístico entre leituras da mesma linha, mas **não entre configurações equivalentes** — as mesmas regras inseridas em ordem inversa recebem Guids distintos e produziriam envelopes distintos para a mesma configuração. A identidade técnica da linha vazava para dentro do hash. Agora o envelope depende **só do que ele diz**.

## Opções consideradas

- **Não bumpar `schema_version` ao preencher um stub** (o conjunto de 17 chaves não muda). Rejeitada: o campo é devolvido ao consumidor em `SnapshotVigenteDto` como discriminante, e dois envelopes estruturalmente diferentes carregariam o mesmo `"1.0"` — dentro da mesma cadeia do mesmo certame.
- **Corrigir o canonicalizador para omitir `null`, cumprindo o item 4 da ADR-0100 à letra.** Rejeitada: exigiria bumpar `algoritmo_hash` e, se aplicada ao utilitário compartilhado, mudaria os hashes de `ObrigatoriedadeLegal` já gravados. Delimitar o item 4 é mais barato e mais honesto — são dois caminhos com duas semânticas, e sempre foram.
- **Um "registro único de dimensões" com teste de reflexão**, para forçar cada story a declarar a dimensão nova num só lugar. Rejeitada: é abstração falsa. Três blocos (`distribuicao`, `modalidades`, `ofertas`) derivam da mesma coleção; período e hashes vêm de parâmetros externos; o Fator de Atenuação das Desigualdades de Acesso (FADA) e a classificação são navegações singulares. Reflexão sobre coleções não garantiria `Include`, obrigatoriedade nem canonicalização — daria a sensação de proteção sem a proteção.

## Consequências

**Positivas.** O envelope ganha a primeira verificação de regressão da sua história, e ela é adversarial (os canários). O contrato precede as seis stories que vão escrevê-lo. Dois modos de falha silenciosos morrem: o bloco real congelado como stub (D8) e o Guid vazando para o hash (D9). A retificação passa a ser tão exigente quanto a publicação (D5).

**Negativas.** Cada story que preencher um bloco terá de bumpar a `schema_version` e regenerar a fixture — atrito deliberado: é o preço de a mudança ser visível. As fixtures crescem uma por versão; é histórico, não duplicação.

**Neutras.** Versões já congeladas **não são recalculadas**: uma versão gravada em `schema_version = "1.0"` permanece com os seus bytes, o seu hash e a sua versão originais. O bump vale para o que vier depois.

## Fora de escopo

- O **conteúdo** dos 7 blocos ainda não construídos — cada um é a sua story.
- A **avaliação dos predicados** de D7. Esta ADR fixa a gramática e o freeze; quem executa é incremento (Inscrição, Homologação, Classificação).
- A **canonicalização portável** (JCS/RFC 8785). O algoritmo corrente (`canonical-json/sha256@v1`) é estável e reproduzível dentro do runtime .NET; a interoperabilidade com outro runtime não é requisito desta fatia.

## Emenda 1 (2026-08-05) — composição hierárquica da ordenação de coleções, e delegação do grafo de dependência

A issue #1069 fechou a ordenação semântica das etapas (`etapas` passa a desempatar por
`Ordem`, depois pelo conteúdo de negócio, nunca só pelo `Id`) e, ao fazê-lo, encontrou uma
leitura ambígua no código que esta emenda corrige na origem: o comentário de classe de
`SnapshotPublicacaoCanonicalizer` rotulava três camadas de ordenação distintas sob o único
nome "D9", quando a decisão original só cobre a terceira. Esta emenda declara a política
corrente por inteiro; não reabre o texto histórico acima.

### E1.1 — D9 continua restrita à chave de conteúdo; a política completa é composição hierárquica

Nenhum array do envelope escolhe UMA das três camadas abaixo — a política aplica-as em
sequência, cada uma decidindo só o que a anterior deixou empatado:

1. **`Ordem` semântica**, quando o campo existe e é atribuído por quem configura — etapas
   (`Ordem` nulo ao fim), critérios de desempate, fases do cronograma, destinos da cascata de
   remanejamento dentro de uma origem, itens de primeiro nível e itens subordinados das regras de comprovação (aqui a
   unicidade de `Ordem` garantida por índice único dispensa qualquer camada seguinte) e
   `valoresDominioDeclarados` (`Ordem`, depois `Codigo` como desempate de NEGÓCIO, não
   técnico);
2. **identidade de negócio única**, quando existe — oferta por `OfertaCursoOrigemId` e,
   dentro da oferta, modalidade por `Codigo` ordinal (não `ModalidadeOrigemId`: ordenar pelo
   Guid técnico da linha seria exatamente o vazamento de identidade técnica para o hash que
   esta camada existe para evitar); condição/recurso/banca pelos seus `*OrigemId`; exigências
   documentais por fase mais tipo de documento (chave PARCIAL: só reduz o empate ao caso raro
   de duas exigências na mesma fase e do mesmo tipo, sem discriminar a coleção inteira
   sozinha);
3. **chave de conteúdo — esta é a D9**, usada onde não há chave natural SUFICIENTE para
   decidir a posição sozinha: arrays sem nenhuma chave de negócio (regras de eliminação —
   cardinalidade múltipla, duas do mesmo código são válidas —, critérios cumulativos,
   ocorrências esperadas, obrigatoriedades) e, explicitamente, o grupo residual que sobra
   depois de uma identidade PARCIAL — o desempate de exigências com fase e tipo idênticos
   (camada 2), onde a chave de negócio existe mas não é total.

Sobre o resultado das três, um desempate TÉCNICO final por `EntityBase.Id` estabiliza a rara
duplicata verdadeira — só onde o Id já é congelado no envelope (etapa, exigência documental).
Não é código morto: o domínio recusa `Ordem` INFORMADA duplicada, não conteúdo repetido, e o
índice único do banco admite múltiplos `NULL` — duas etapas classificatórias com o mesmo
nome, caráter, peso e nota mínima, ambas sem `Ordem`, são aceitas e precisam de um desempate
alcançável.

### E1.1b — o que a ordem semântica de cada array SIGNIFICA

Registrar a camada não basta — nomear cada array de `Ordem` semântica pelo que a posição dele
**decide no domínio**, não só pela regra técnica que a produz:

| Caminho | O que a ordem significa |
|---|---|
| `etapas` | organização opcional da apresentação — NÃO é parcela do divisor da média (caráter e peso decidem isso) nem precedência de execução; nenhum consumidor a lê como sequência |
| `cascataRemanejamento.ordens[].destinos` | prioridade legal de tentativa de remanejamento — muda para ONDE a vaga é oferecida primeiro, e pode mudar quem é convocado (UNI-REQ-0056) |
| `criteriosDesempate` | refinamento sequencial do empate — o primeiro critério é aplicado antes do seguinte, e só desempata o resíduo que sobrar |
| `cronogramaFases.fases` | ordem cronológica e jurídica — base de períodos, precedências entre fases e prazos de recurso |
| `fatosColetados` | ordem de exibição e coleta no formulário; também limita toda pré-condição a citar só fato ANTERIOR |
| `regrasDeComprovacao` e `regrasDeComprovacao[*].itens` | posição declarada no fluxo documental — a álgebra de satisfação (grupos E/OU) é comutativa, a apresentação ao candidato não |
| `regrasDerivacao[].regras` | ordem configurada de avaliação da derivação, incluindo qual regra é incondicional |
| `documentosExigidos.metadadosDados[].valoresDominioDeclarados` | ordem de apresentação das opções de um fato de seleção no formulário |
| `grafoDependencia.ordemTopologica` | ordem produtor→consumidor entre campo, fato e exigência — delegada ao domínio, ver E1.2 |

### E1.2 — `grafoDependencia.nos`/`arestas`/`ordemTopologica` é delegação, não uma quarta camada

O grafo de dependência conjunto não é ordenado pela projeção do envelope: o value object de
domínio já devolve nós, arestas e ordem topológica na sua forma padrão (Kahn, com a ordem
de coleta efetiva como prioridade e `(Classe, Codigo)` como desempate), e o canonicalizador só
serializa o que recebe, sem reordenar. Registrar isto como delegação evita a leitura de que
"toda ordenação acontece na projeção": quem reordenasse `ordemTopologica` alfabeticamente, por
engano, destruiria o testemunho produtor→consumidor que o array existe para provar.

### Fora desta emenda

Contagem de blocos/chaves do envelope: fatia de #1083. Política de fixture única versus
fixture-por-`schema_version`: fatia de #1053. Esta emenda não reabre nenhuma das duas.

## Emenda 2 (2026-08-06) — golden fixture da forma corrente antes da primeira publicação

Esta emenda corrige o alcance histórico da D2, sem reescrever as decisões originais: o
regime de fixtures por `schema_version` pressupunha o registro de codecs por versão que a
Emenda 2 da ADR-0110 aposenta para o período pré-publicação.

### E2.1 — D1 continua valendo; o trem coordenado não cria duas formas publicáveis sob a mesma versão

A **D1 continua valendo integralmente**: toda mudança de forma do envelope avança a versão
corrente. Não é permitido deixar de avançar uma versão porque a alteração pareça pequena ou
porque apenas um bloco provisório ganhou conteúdo real.

Antes de haver produção ou certame publicado, mudanças de forma que pertencem ao mesmo período
e **só fazem sentido publicadas juntas** formam um trem coordenado. As entradas anteriores
regeneram a golden fixture sem avançar a versão; a última entrada faz o único avanço que
fecha o trem. Isto não é exceção à D1: nenhuma forma intermediária é publicável, portanto
nunca há dois envelopes distintos publicados sob a mesma `schema_version`.

O trem que fechou a forma `0.0.6` é o caso exercido: `315e4ca0` (valores selecionáveis),
`339c1f87` (conjuntos simples), `3dab71a6` (cláusulas de predicado) e `69e01405`
(divulgação) regeneraram a golden fixture ainda em `0.0.5`; `b29741ee` fez o avanço único
para `0.0.6` e regenerou a fixture final. A regra vale somente antes do primeiro certame
publicado em qualquer ambiente, inclusive homologação. A partir dele, cada mudança de forma
exige o seu próprio avanço.

> **Nota (2026-11-20) — o limite da E2.1 é a produção, e a versão avança uma vez por entrega.** A emenda às ADRs 0109 e 0110 feita pela [ADR-0137](0137-formularios-por-finalidade-e-modelos-por-tipo-de-processo.md), mantida pela [ADR-0171](0171-formularios-do-processo-ligados-as-fases.md), levou o limite acima, "primeiro certame publicado em qualquer ambiente, inclusive homologação", para a primeira publicação **em produção**: os processos de homologação são descartáveis e são recriados quando a forma muda. Decide-se agora como a versão avança até lá: cada entrega que muda a forma do envelope (o conjunto de mudanças que chega junto à `main`) avança a `schema_version` **uma vez só**, junto com a sua última mudança de forma; as mudanças de forma anteriores da mesma entrega só regeneram a golden fixture, como no fechamento da forma `0.0.6` acima. As formas intermediárias não são implantadas sozinhas, e a D1 continua cumprida. A partir da primeira publicação em produção, cada mudança de forma exige o seu próprio avanço.
>
> **Nota (2026-11-23) — envelope único, sem avanço de versão, até a primeira publicação em produção.** Decisão do líder técnico (23/11/2026). Até a primeira publicação em produção, que é o limite da ADR-0137, há um envelope só: o atual, identificado por `0.0.57` na data desta nota (hoje é `0.0.59`, número que o código grava), editado no lugar. O número não muda a cada mudança de forma nem a cada entrega. Até esse limite não se aplicam o avanço da `schema_version` a cada mudança de forma (D1), o trem coordenado da E2.1 e a nota de 20/11 ("a versão avança uma vez por entrega"). Cada mudança de forma edita o envelope atual e gera de novo os envelopes de referência dos testes. O leitor lê só o envelope atual; os leitores de formas anteriores são removidos, sem compatibilidade com elas. Os processos de homologação são descartáveis e são criados de novo quando a forma muda (ADR-0137).
>
> A partir da primeira publicação em produção, a versão publicada não muda mais: ela fica com os seus bytes, o seu hash e a sua versão, a D1 volta a valer, e a primeira mudança de forma depois dela avança a versão e preserva a leitura da versão anterior (ADR-0110, D1 e E2.2). O número da 1.0.0 e quando ela sai são decisão do líder técnico.
>
> O envelope atual traz, em cada objeto que grava valor de enum pelo código, o subobjeto `contexto`, com o rótulo de cada um desses valores, como foto do momento da publicação; o `contexto` entra nos bytes e no resumo da versão, e o leitor decide só pelo código (ADR-0176, emenda 3; ADR-0172, emenda de 23/11).

### E2.2 — Cai a fixture por versão; permanece a prova de fidelidade da forma corrente

Cai a parte da D2 que manda manter uma golden fixture por `schema_version`. Enquanto vigora
o codec único, mantém-se somente a golden fixture da versão corrente, como prova de
fidelidade byte a byte; a fixture da versão anterior sai no mesmo commit que avança a versão.
No fechamento `b29741ee`, as fixtures `0.0.5` foram renomeadas para `0.0.6` e a `0.0.4`,
órfã, foi removida.

Permanece a outra parte da D2: mudar a forma sem regenerar a golden fixture corrente é
impossível, e o diff continua tornando a mudança visível. Quando o primeiro certame for
publicado em qualquer ambiente, inclusive homologação, volta o regime de preservação por
versão da ADR-0110; então cada versão publicada terá a sua golden fixture preservada.

## Emenda 3 (2026-08-24) — a identidade da versão sai do nome do arquivo

A Emenda 2 derrubou a fixture por `schema_version` e manteve só a da forma corrente, com a
anterior saindo no mesmo commit que avança a versão. Ela descreveu o mecanismo pelo caso então
exercido — renomear `envelope-0.0.5.json` para `envelope-0.0.6.json` —, e o nome versionado
sobreviveu como resíduo do regime que a própria emenda aposentou.

### E3.1 — A fixture tem nome fixo; a versão que ela congela é declarada ao lado

As golden fixtures passam a se chamar `envelope.json`, `envelope-cascata.json` e
`envelope-rico.json`. A `schema_version` que elas congelam é declarada em
`Fixtures/schema-version.txt` e comparada à do canonicalizador por teste próprio.

A versão não pode entrar no conteúdo da fixture: ela é o payload padrão puro, e qualquer
acréscimo a faria deixar de ser byte-idêntica ao envelope emitido — que é a única coisa que a
fixture existe para provar.

**Consequência:** avançar a versão deixa de exigir renomear três arquivos. Os dois modos de
falha que a D2 protege continuam cobertos, e nenhum deles depende do nome: bumpar sem atualizar
a declaração falha no teste de versão; mudar a forma sem regenerar falha na comparação byte a
byte. A cobertura é a mesma de antes também no que ela nunca teve — no regime de nome
versionado, satisfazer a verificação sem congelar forma nova era questão de renomear o arquivo, assim
como aqui é de editar uma linha.

### E3.2 — As fixtures de versões mortas saem

As fixtures das versões `0.0.6` a `0.0.11` foram removidas. Sob codec único elas não eram
lidas por teste nenhum: não há decoder que as reidrate, e nenhum certame publicado cuja forma
elas reproduzam. Mantê-las sugeria um versionamento de fixture que a Emenda 2 já havia
encerrado.

**Consequência:** o diretório passa a conter exatamente o que a verificação usa — três corpus da forma
corrente e a versão que eles congelam.

### Fora desta emenda

O retorno ao regime de preservação por versão quando o primeiro certame for publicado em
qualquer ambiente, previsto no fecho da Emenda 2, **não** é alterado aqui. A partir dele, cada
versão publicada terá a sua golden fixture preservada, e a identidade volta a precisar de
artefato próprio por versão.

> **Emendada pela ADR-0137:** o codec único e a golden fixture só da forma corrente valem até a primeira publicação em produção, e não em qualquer ambiente; processos de homologação são recriados quando a forma muda.

## Emenda 4 (2026-11-21) — a identidade da linha entra no envelope quando algo fora da versão a referencia

Esta emenda registra o critério que a E1.1 pressupunha ao falar do "Id já congelado no envelope" e
estende esse critério às bancas da fase e da etapa. Não reabre a D9 nem a E1.1.

### E4.1 — Guarda-se a identidade quando algo fora da versão aponta para a linha

O envelope guarda o identificador da linha quando algo fora da versão publicada aponta para ela, ou
quando a retificação precisa reconhecer a mesma linha em duas versões. Já é o caso das fases, das
etapas, dos itens de avaliação e dos produtos. Passa a ser o caso das bancas da fase e da etapa: a
designação dos integrantes, a atribuição da inscrição e o julgamento do recurso apontam para a banca
da versão em vigor, e a retificação compara as bancas da versão publicada com as da nova.

A identidade permanente de bancas de fase e de etapa é registrada em `bancas`, conforme a [ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md). A designação referencia essa identidade comum; o envelope conserva o UUID já publicado.

A posição da banca dentro do tipo não serve de identidade, porque muda quando o autor reordena as
bancas ou retira uma delas.

### E4.2 — A identidade da banca não decide a ordem da banca

A D9 e a E1.1 continuam valendo como estão, inclusive o desempate técnico final por
`EntityBase.Id` que a E1.1 admite só onde o Id já é congelado no envelope, para estabilizar a rara
duplicata verdadeira. Esta emenda não estende esse desempate às bancas.

Para as bancas da fase e da etapa, o código do tipo e a posição dentro do tipo substituem a
ordenação que a E1.1 descrevia pela origem (`*OrigemId`, camada 2). O par código do tipo e posição é
chave de ordenação única no lugar, garantida por restrição única, e por isso decide a ordem
sozinho: o identificador da banca não determina a posição dela no envelope, nem como desempate. A
posição tem sentido de negócio — é o número que distingue "Banca de entrevista 1" de "Banca de
entrevista 2" —, e reordenar as bancas muda o envelope e o hash.

### E4.3 — O hash identifica a publicação, não a configuração abstrata

Duas configurações equivalentes cujas linhas têm identidades diferentes produzem envelopes e hashes
diferentes. Isso já valia para fases e etapas. Quem precisar comparar o conteúdo de duas
configurações normaliza as identidades de forma declarada, como a golden fixture já faz, e compara o
restante byte a byte.

**Consequência:** o leitor das bancas exige o identificador e a posição no tipo, e reconstrói a banca
com o identificador gravado. Uma banca reidratada com identificador novo deixaria de corresponder às
referências feitas a ela.

### Fora desta emenda

Outras coleções passam a guardar identidade pelo mesmo critério da E4.1, quando surgir referência de
fora da versão. A forma nova das bancas entra no avanço único que fecha o conjunto coordenado de
commits em que ela é introduzida; D1 e E2.1 não mudam.

## Emenda 5 (2026-11-21) — códigos de contrato no conteúdo congelado

Os valores migrados para o catálogo da ADR-0176 são escritos pelo código declarado em cada membro. A mudança da forma publicável exige nova versão do esquema e atualização das referências. Enquanto não houver uso real, a versão corrente não conserva conversão da forma anterior.

## Emenda — aprovação das referências

Os testes comparam o resultado à referência aprovada e indicam o arquivo obtido quando há divergência. A aprovação e a cópia para o arquivo versionado são explícitas, conforme o [procedimento de referências](../../CONTRIBUTING.md#aprovação-de-referências-de-teste).

## Emenda 6 (2026-11-23) — motivos de decisão e prova presencial

Decisão do líder técnico (23/11/2026). O envelope atual ganha dois blocos, que entram nos bytes e no resumo da versão. O leitor exige as duas chaves.

### E6.1 — Os blocos

- **`motivosDeDecisao`**: os motivos de decisão do processo em vigor na versão, cada um com o lugar (`faseChave` ou `etapaChave`), `tipoDeDecisaoCodigo`, `codigo`, `descricao`, `subclassificacao`, `sentido`, `versaoDoEditalDeEntrada` e `justificativaDaInclusao`. O rótulo do sentido vai no `contexto` (ADR-0176, emenda 3). O motivo retirado numa retificação não aparece na versão em que saiu nem nas seguintes. Lista vazia quando o processo não escolheu motivo.
- **`provaPresencial`**: `temProvaPresencial` e `municipios`, cada um com `codigoIbge`, `uf` e `nome`. O nome é o que o Geo devolveu na conferência da publicação ou da retificação. Ele é campo comum do bloco, e não vai no `contexto`, porque não é rótulo de valor de enum. Sem prova presencial, `municipios` é a lista vazia. Os municípios são as cidades em que o candidato pode fazer a prova, e não o local exato: o endereço e a sala saem no ensalamento e na distribuição dos candidatos (UNI-REQ-0042), fora deste bloco.

Os dois blocos estão sempre presentes, como manda a D4 (todos os blocos no formato padrão estão presentes, item 10 da ADR-0100).

### E6.2 — Ordem e identidade

- Os municípios seguem a posição declarada, gravada na coluna `posicao`. A posição tem sentido de negócio (a ordem em que o edital lista os municípios), e reordenar muda o envelope e o hash.
- Os motivos ordenam pela chave natural, em ordem ordinal: o código do tipo de decisão, o código do motivo (em NFC) e o lugar, primeiro o tipo do lugar (fase ou etapa) e depois a chave dele. A chave natural é única no processo e decide a ordem sozinha.
- Nenhum dos dois blocos guarda o identificador da linha (E4.1). A escolha da cidade de prova cita o município pelo código do IBGE. A decisão sobre o candidato cita o motivo pela chave natural, que não muda entre versões, porque a chave do lugar é formada uma vez e não muda mais (ADR-0172, emenda de 23/11).

### E6.3 — Exposição

- `provaPresencial` é público: a lista dos municípios é parte pública do edital (UNI-REQ-0407).
- `motivosDeDecisao` é interno: a justificativa da inclusão não é apresentada ao candidato (UNI-REQ-0124).

A classificação de cada bloco é registrada em `ClassificacaoDosBlocosDoCertame`, como para os blocos existentes.

**Consequência:** os três envelopes de referência dos testes são gerados de novo. A exportação da versão publicada lê os dois blocos do documento congelado, nunca das tabelas.

## Emenda 7 (2026-11-23) — o nome do processo no documento congelado

O documento congelado guarda, no primeiro nível, o `nome` do processo seletivo, com o mesmo nome da `v1` (`identificacao.nome`). É obrigatório, tem de 1 a 300 caracteres e é gravado em NFC; o leitor exige a chave. É lido do próprio processo ao congelar, na publicação e na retificação, e entra nos bytes e no resumo criptográfico. A página pública, a busca e a exportação da versão publicada tiram o nome do documento congelado, nunca do processo gravado no banco. A D1 e a nota de 23/11 sobre a versão não mudam: o envelope continua em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda o nome do processo muda o resumo da versão.

## Emenda 8 (2026-11-25) — a chave do endereço web da unidade administradora

No documento congelado, o objeto da unidade administradora guarda o identificador no endereço web
da unidade na chave `identificadorNoEnderecoWeb`, com a mesma grafia das outras chaves do documento.
A chave `slug` deixa de existir. O valor tem no máximo 64 caracteres, o mesmo limite do
identificador no cadastro da unidade.

A chave entra nos bytes e no resumo (hash) da versão; trocar seu nome muda o resumo de todo
documento já escrito. A gravação e a leitura usam somente a chave nova, e nenhum leitor aceita a
chave antiga. A versão do envelope não muda: até a primeira publicação em produção, há um envelope
só, o atual, editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e os processos
de homologação são recriados. Versões já publicadas em produção manteriam seus bytes e seu resumo,
mas ainda não existem versões publicadas em produção.

## Emenda 9 (2026-11-25) — consequências do descumprimento

Pela [ADR-0179](0179-consequencia-do-descumprimento-declarada-na-parte-do-processo.md), o documento congelado inclui as consequências declaradas na exigência, no grupo de comprovação, na banca e no formulário, e a propriedade `abrePrazoParaReenvio` da exigência e do grupo. Até a primeira publicação em produção, esses campos entram no documento e no resumo editados no lugar, sem versão nova.

## Emenda 10 (2026-11-26) — o cadastro de reserva por chamada no documento congelado

O documento congelado guarda o bloco `cadastroDeReserva`, com o cadastro de reserva que o processo declara (UNI-REQ-0354, UNI-REQ-0355). O bloco é uma lista, sempre presente, ordenada pelo número da chamada. Cada item tem `numeroDaChamada`, `pessoasDaReservaPorVaga` e `participacaoDaReserva`: o código da opção que o edital escolheu para a reserva da chamada, `ANTECIPA_A_HABILITACAO` ou `ASSUME_NA_MESMA_CHAMADA` (UNI-REQ-0505), com o rótulo em `contexto`. A chamada declarada com zero pessoas é a chamada sem reserva, consta na lista e grava a participação nula, sem `contexto`; a chamada com pessoas da reserva exige a opção, sem valor padrão. O processo que não declara cadastro de reserva grava a lista vazia.

O bloco entra nos bytes e no resumo (hash) da versão. É lido do próprio processo ao congelar e, na recodificação, da configuração publicada. A leitura exige as três chaves de cada item e aplica de novo a declaração do domínio: a quantidade ausente ou negativa, o número menor que 1, a chamada repetida, a opção ausente com pessoas da reserva, a opção com quantidade zero e a opção desconhecida recusam o documento, com o caminho do item. É um bloco interno, registrado em `ClassificacaoDosBlocosDoCertame`: a página pública do certame não o mostra. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda o cadastro de reserva muda o resumo da versão.

## Emenda 10 (2026-11-26) — a manifestação de interesse no documento congelado

O documento congelado guarda o bloco `manifestacaoDeInteresse`, com como o edital prevê a manifestação de interesse depois da 1ª chamada (UNI-REQ-0503). O bloco está sempre presente e é um valor só: o código `UMA_VEZ` ou `CONFIRMA_A_CADA_CHAMADA`, ou nulo quando a manifestação não é prevista. Não existe código para "não prevista", e qualquer dos dois códigos prevê a manifestação e a exige. O bloco não traz rótulo: o rótulo vem do catálogo do código na leitura do processo, e o `contexto` de rótulos é por objeto, não por valor solto na raiz.

O bloco entra nos bytes e no resumo (hash) da versão. É lido do próprio processo ao congelar e, na recodificação, da configuração publicada. A leitura aceita texto ou nulo e aplica de novo a declaração do domínio: o código que o catálogo não conhece recusa o documento, no caminho `manifestacaoDeInteresse`, sem repetir o valor. É um bloco interno, registrado em `ClassificacaoDosBlocosDoCertame`: a página pública do certame não o mostra. A declaração não é obrigatória para publicar. O prazo da manifestação não é declarado: é da publicação de cada chamada. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda a manifestação muda o resumo da versão.

## Emenda 11 (2026-11-27) — a fase organizada em chamadas no documento congelado

Cada fase do cronograma guarda a marca `organizadaEmChamadas`, copiada do cadastro de fases ao congelar, junto de `coletaInscricao` e `coletaSolicitacaoIsencao`. A marca é obrigatória em toda fase, verdadeira ou falsa, entra nos bytes e no resumo (hash) da versão e é lida do próprio documento: alterar o cadastro vivo depois não muda a versão publicada. A conferência de que toda fase com a marca tem ao menos um formulário obrigatório lê só a marca congelada. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda a marca de uma fase muda o resumo da versão.

## Emenda 12 (2026-11-28) — o nome da modalidade no documento congelado

Cada modalidade de `modalidades` guarda `nome`, o nome obrigatório que o cadastro da modalidade tem, ao lado de `codigo` e `descricao`. O nome é um texto não vazio de até 200 caracteres, copiado do cadastro quando a distribuição de vagas é gravada (ADR-0061): renomear a modalidade no cadastro depois disso não muda o processo nem a versão publicada. Ao usuário a modalidade aparece como o código seguido do nome.

O campo entra nos bytes e no resumo (hash) da versão. A leitura exige o `nome` de cada modalidade, recusa o texto vazio, só de espaços ou acima de 200 caracteres, com o caminho do item e sem repetir o valor. O esquema da configuração (`v1`) traz `nome` como propriedade só de leitura, ignorada na importação. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda o nome copiado de uma modalidade muda o resumo da versão.

## Emenda 13 (2026-11-28) — a importação do resultado no documento congelado

O documento congelado guarda o bloco `importacaoDoResultado`, com o que o processo de resultado importado declara da importação. O bloco está sempre presente: é nulo quando o processo não declara a importação, ou um objeto com `relatorios`, a lista na ordem declarada de `leiauteCodigo` e `leiauteVersao`, e `primeiraFaseDepoisDaImportacaoId`, o identificador da fase do cronograma ou nulo quando ainda não declarada.

O bloco entra nos bytes e no resumo (hash) da versão. É lido do próprio processo ao congelar e, na recodificação, da configuração publicada, de modo que a retificação herda a fase da versão publicada. A leitura exige as duas chaves do bloco e as duas de cada relatório, aplica de novo a declaração do domínio e recusa o documento cuja primeira fase não está no cronograma do mesmo envelope. É um bloco interno, registrado em `ClassificacaoDosBlocosDoCertame`: a página pública do certame não o mostra. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** os três envelopes de referência dos testes são gerados de novo, e a retificação que muda a importação muda o resumo da versão.

## Emenda 14 (2026-11-28) — os ciclos novos declarados na retificação

O bloco `retificacao` do documento congelado ganha `ciclosNovos`, os itens do edital cujo resultado preliminar já publicado, com o prazo de recurso aberto, a retificação manda publicar de novo em novo ciclo (UNI-REQ-0282; [ADR-0167](0167-servicos-de-aplicacao-com-dependencia-no-construtor-e-orquestrador-do-congelamento.md), emenda 1). Cada item tem `lugar` (`tipo` FASE ou ETAPA e `id`, o tipo de fase de origem da fase ou o identificador da etapa, como no bloco `motivosDeDecisao`), `atoCodigo` e `papel`, com o rótulo do papel em `contexto` (ADR-0176, emenda 3). A lista está sempre presente no bloco, vazia quando a retificação não abre ciclo novo, e é ordenada pela identidade do item do edital, em ordem ordinal. A primeira publicação continua sem o bloco `retificacao` e, portanto, sem ciclo novo.

A lista entra nos bytes e no resumo (hash) da versão, é gravada com a versão que a retificação congela, sem tabela própria, e é a fonte de quem publica o novo preliminar no ciclo aberto por essa versão. A leitura exige a chave e as do item, o tipo do lugar e o papel conhecidos, e que cada item exista no cronograma ou nas etapas do mesmo documento; fora disso, recusa o documento com o caminho do item. A página pública do certame não mostra a lista. A versão do envelope não muda: segue em `0.0.57` (número da época; hoje é `0.0.59`), editado no lugar.

**Consequência:** a retificação que declara ciclo novo muda o resumo da versão. Os três envelopes de referência dos testes não têm retificação e são gerados de novo sem diferença; a forma do bloco é fixada por teste próprio.

## Emenda 15 (2026-11-30) — quantidades de escolhas no documento congelado

O documento congelado guarda, para cada dado com opções do processo, as quantidades mínima e máxima de escolhas no campo coletado, ao lado de `valoresSelecionaveis`. A publicação e a retificação copiam as quantidades da configuração do rascunho. Elas integram os bytes e o resumo da versão, conforme a [ADR-0136](0136-catalogo-de-fatos-do-candidato-administravel.md).

Até a primeira publicação em produção, o envelope segue em `0.0.59`, editado no lugar, sem versão nova.

**Consequência:** o resumo da versão muda para o processo que tem quantidades; os três envelopes de referência dos testes mudam.

## Emenda 16 (2026-12-13) — leitura das versões publicadas e entrega coordenada da 0.0.60

A versão 0.0.59 já foi publicada. As alterações de bancas, conferência e sessão/liberação ampliam o conteúdo congelado e são entregues de maneira coordenada. A leitura das versões publicadas deve preservar a evidência que rege cada processo.

As mudanças de bancas, conferência, sessão e liberação compõem uma única forma publicável do envelope, identificada por `0.0.60`. As três entregas devem estar integradas antes de habilitar a gravação dessa versão em qualquer ambiente. A primeira publicação em produção, na `0.0.59`, iniciou a preservação por versão. Cada mudança da forma publicável desde esse marco exige nova `schema_version`, conforme a D1.

O leitor conhece as capacidades de cada versão por assunto e exige as chaves daquela versão: campos introduzidos na 0.0.60 são obrigatórios nela, com `null` explícito para ausência, e proibidos na 0.0.59. A ausência de `admiteConferencia` na cópia do tipo de etapa da 0.0.59 é lida como `false`. Não se criam tipos ou arquivos nomeados por versão. A escrita de novos envelopes usa somente a versão corrente; a 0.0.59 permanece reconhecida para leitura.

**Consequência.** Os envelopes de referência das versões publicadas são preservados. A prova de compatibilidade usa os bytes e o resumo de integridade registrados em produção para os dois processos publicados na `0.0.59` e compara a exportação de cada processo com a respectiva exportação original preservada. O teste pode calcular o resumo dos bytes para conferi-lo com o valor registrado. A leitura histórica usa o valor registrado. A E2.2 da [ADR-0110](0110-retificacao-como-sessao-editorial.md) recebe nota que a alinha a esta emenda.

### Complemento (2026-12-13)

A forma coordenada `0.0.60` congela a chave e o UUID das referências aceitas. A leitura histórica usa exclusivamente a versão gravada.

Antes de liberar a escrita, o item da lista de conferência guarda `condicoes` no lugar de `modalidadesDaConvocacao` dentro desta mesma `0.0.60`, conforme a emenda «Uma lista por banca e condições dos itens» da [ADR-0172](0172-esquema-json-versionado-do-documento-de-configuracao.md). Não se cria outra versão por essa alteração.

Esta é a mesma e única `0.0.60` coordenada desta emenda. A exportação projeta as chaves, e a leitura usa os identificadores da própria versão congelada, mesmo se a banca deixar a configuração vigente. Os dois editais em `0.0.59` preservam bytes, SHA-256, ETag e exportação.

### Complemento (2026-12-15)

A mesma `0.0.60` coordenada recebe duas declarações decididas pelo líder técnico em 15/12/2026: `impedeQuemAvaliouDeJulgarORecurso` em cada banca ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 10) e `permiteEnviarComOCadastroEmAnalise` em cada formulário ([ADR-0171](0171-formularios-do-processo-ligados-as-fases.md), Emenda 10). Nessa forma, as duas chaves são obrigatórias, com `null` explícito para ausência; `null` significa que o autor não declarou o impedimento e que o formulário permite o envio com o cadastro em análise. A `0.0.59` não as traz e mantém a sua leitura. Não se cria outra versão por essas declarações. A mesma regra vale para `criterioDeAtribuicaoDoRecurso` em cada banca ([ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 12): chave obrigatória na `0.0.60`, com `null` explícito para ausência, que significa atribuição sem preferência.

O envelope guarda `impedeQuemAvaliouDeJulgarORecurso` como `true`, `false` ou `null`, sem reduzir; `null` significa que o autor não declarou. Só `true` impede o recurso por quem avaliou. O leitor da `0.0.60` exige a chave em cada banca e a `0.0.59` a recusa. A exportação omite a chave quando o valor é `null`.

### Complemento (2026-12-15) — assinantes da fase

**Este complemento foi substituído, quanto aos assinantes, pela Emenda 19, abaixo.** A lista de assinantes não entra na `0.0.60`: a chave `assinantes` é recusada até a `0.0.62`, e a forma que a guarda é a `0.0.63`. O texto abaixo registra a decisão de 15/12/2026 ([ADR-0193](0193-o-codigo-do-assinante-e-a-conta-autenticada-vinculada-no-primeiro-aceite.md)), com a chave obrigatória e `null` ou `[]` como ausência, que deixa de valer.

A lista guarda os identificadores das contas, na ordem declarada, e a ordem entra nos bytes e no resumo (hash) da versão. **Exceção à normalização de texto:** o perfil aplica NFC aos textos de valor, mas o identificador da conta é preservado literalmente e comparado em ordem ordinal, porque dois identificadores opacos distintos não podem virar o mesmo texto. A leitura da `0.0.63` confere esse campo sem normalizar. O nome de quem assina não entra na versão: é lido do cadastro na emissão.

**Consequência.** Os dois editais publicados na `0.0.59` preservam bytes, SHA-256, ETag e exportação. A mudança da lista, inclusive só da ordem, muda o resumo da versão. Quem pode fazer essa mudança numa versão publicada é regido pela [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emendas 7 e 8, que limitam a mudança a item sem emissão registrada nem publicação; este complemento não amplia essa autorização.

O envelope guarda `permiteEnviarComOCadastroEmAnalise` do formulário como `true`, `false` ou `null`, sem reduzir os valores: `null` significa que a opção não foi declarada e vale «Sim»; `true` e `false` são declarações explícitas, e a exportação as preserva. O leitor da `0.0.60` exige a chave em cada formulário, e a `0.0.59` a recusa.

## Emenda 17 (2026-12-13) — ordem dos formulários na versão publicada

**Contexto.** Hoje a gravação ordena os formulários por código. Na retificação, a [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emenda 3, exige que as inclusões fiquem ao fim da lista e que as partes mantidas conservem sua ordem.

**Decisão.** A versão nova preserva, na lista de formulários, a ordem aprovada no documento da retificação: os formulários mantidos conservam a ordem relativa e os incluídos ficam no fim. A retificação recusa inclusão fora do fim e reordenação, com a recusa existente de alteração ainda não aceita; a comparação distingue uma da outra e emite as duas recusas quando forem independentes. Para os formulários, a Emenda 3 da [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md) vale como ordem relativa: uma retirada pode deslocar a posição dos formulários que ficam, sem reordená-los. A ordem validada é transportada até a entrada da canonicalização, gravada na própria lista `formularios` do envelope e seguida na exportação.

O leitor da forma nova confere que cada código é válido e único em qualquer posição, sem exigir ordem por código. Os leitores das formas já publicadas conservam suas regras. Como a forma aceita pelo leitor muda, ela é registrada como forma própria `0.0.61`, posterior à `0.0.60` coordenada. A gravação da forma nova só é habilitada depois da entrega coordenada da `0.0.60`.

**Consequência.** Os envelopes já publicados conservam seus bytes, resumo de integridade, ETag e exportação. Não é necessária coluna nem tabela nova.

## Emenda 18 (2026-12-15) — público das etapas e modalidades das bancas na versão publicada

**Contexto.** A versão publicada precisa guardar a condição de público de cada etapa e as modalidades declaradas por cada banca, conforme as ADRs [0172](0172-esquema-json-versionado-do-documento-de-configuracao.md) e [0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md).

**Decisão.** A forma congelada nova leva a condição de público das etapas e a lista explícita de modalidades das bancas. As declarações são exigidas onde a regra se aplica; a ausência preservada em fase iniciada ou concluída segue a Emenda 11 da [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md). O número da forma será o próximo livre da série `0.0.6x` no momento da integração: hoje, `0.0.62`, pois `0.0.61` pertence à ordem dos formulários.

**Consequências.** A versão antiga continua lida como foi publicada, sem declaração acrescentada nem abrangência presumida. Seus bytes e SHA-256 são preservados, e a exportação omite a propriedade ausente.

Na forma `0.0.62`, as chaves `condicaoDoPublico` e `modalidadesDaConvocacao` são obrigatórias e aceitam `null` explícito como declaração ausente; listas vazias são recusadas. O leitor valida a forma, sem inferir a proteção da fase a partir do envelope. A conferência da publicação ou da retificação decide se a ausência é admissível.

## Emenda 19 (2026-12-16) — assinantes da fase na forma 0.0.63

**Contexto.** O complemento de 15/12/2026 da Emenda 16 previa a lista de assinantes de cada fase dentro da `0.0.60`, com a chave obrigatória e `null` ou `[]` como ausência. Essa previsão não pôde ser cumprida: as retificações do processo seletivo de 2027 do PSR e da Medicina saem na `0.0.62`, sem assinantes, e acrescentar a chave a uma forma já em uso muda a forma publicada, o que a D1 desta decisão proíbe sem versão nova.

**Decisão.** Decisão do líder técnico (16/12/2026). Esta emenda substitui o complemento sobre assinantes da Emenda 16. Novas publicações e retificações gravam a forma `0.0.63`. Em cada fase, a ausência de `assinantes` significa que a fase está sem lista. A gravação omite a chave nesse caso. Quando presente, a lista contém pelo menos um código. O leitor recusa `null` e `[]`. Os códigos das contas são preservados literalmente, na ordem declarada. A exceção à normalização NFC se limita a esses códigos, na gravação e na conferência dos bytes. A ordem integra os bytes usados para calcular o SHA-256. O nome é lido do cadastro na emissão. Até `0.0.62`, a chave `assinantes` é recusada e sua ausência significa que a fase está sem lista. As versões anteriores conservam a forma, os bytes, o SHA-256, o ETag e a exportação. A leitura do público das etapas e das modalidades das bancas usa a versão gravada. A `0.0.62` e a `0.0.63` seguem as mesmas regras para esses campos.

**Consequências.** Os processos já publicados e as retificações em `0.0.62` não mudam. A mudança da lista, inclusive só da ordem, muda o resumo da versão. Quem pode mudar a lista numa versão publicada continua regido pela [ADR-0175](0175-o-processo-publicado-nao-tem-edicao-direta-nem-sessao-editorial.md), Emendas 8 e 13; esta emenda não amplia essa autorização. A gravação da `0.0.63` só é habilitada depois da entrega da `0.0.62`. Os registros publicados de referência da `0.0.63` são gerados de novo, e a prova de compatibilidade cobre: a omissão aceita, `null` e `[]` recusados, códigos literais, ordem no resumo e preservação das versões anteriores.

## Emenda 20 (2026-12-18) — bloco de preenchimento das vagas na próxima forma da versão publicada

**Contexto.** A [ADR-0196](0196-o-calculo-da-classificacao-e-feito-por-processo-inteiro-e-fica-registrado-sem-mudar.md) cria um bloco único em que o processo declara a ordem de ocupação das modalidades, o quadro de remanejamento e o momento do remanejamento. A forma vigente guarda só a ordem de remanejamento (`ordemDeRemanejamento`).

**Decisão.** A chave nova `preenchimentoDasVagas` entra na próxima forma da versão publicada, depois da forma `0.0.63`; o número é o próximo livre da série `0.0.6x` no momento da integração (hoje, `0.0.64`). Cada uma das três declarações do bloco cita uma regra do catálogo por código e versão, e o bloco traz a lista de modalidades nos conjuntos fechados. Na forma nova, `preenchimentoDasVagas` substitui `ordemDeRemanejamento`. Nas formas anteriores, `ordemDeRemanejamento` continua sendo lida como foi publicada, sem declaração acrescentada.

**Consequências.** Acrescentar a chave muda a forma publicada, o que a decisão D1 desta ADR exige versionar. As versões anteriores conservam forma, bytes e SHA-256. Os registros publicados de referência da forma nova são gerados por comando, e a prova cobre a leitura das formas anteriores sem o bloco.

## Emenda 21 (2026-12-18) — cobertura do calendário na configuração publicada

**Contexto.** Uma lista de dias não úteis não informa quais datas o responsável pelo calendário conferiu. Sem essa informação, uma data que o calendário não conhece seria tratada como dia útil na contagem dos prazos (UNI-REQ-0679).

**Decisão.** Decisão do líder técnico (18/12/2026). O cadastro declara o primeiro e o último dia civil em que o calendário está completo, e a declaração é obrigatória em todo calendário novo. Ao publicar ou retificar o edital, a Seleção copia as duas datas com a identificação, a versão e os dias não úteis do mesmo calendário, na forma `0.0.64`. As chaves `inicioDaCobertura` e `fimDaCobertura` ficam dentro de `calendarioDiasUteis`, são obrigatórias quando o calendário está presente e entram nos bytes oficiais e no SHA-256. Até a `0.0.63` as chaves não existem e a leitura devolve cobertura ausente. Ao divulgar um resultado recorrível, a Seleção usa exclusivamente essa cópia e recusa a divulgação quando a data civil da divulgação, qualquer data que a contagem precise classificar ou o fim do prazo cair fora do período coberto. O fim exclusivo pode coincidir com a meia-noite local seguinte ao último dia coberto, quando o saldo já zerou. Um calendário vigente sem cobertura declarada recusa a publicação e a retificação cuja contagem distingue dia útil.

**Consequências.** As versões publicadas mantêm a forma, os bytes, o resumo e o ETag, e a leitura delas continua igual. Uma versão sem cobertura declarada precisa de retificação, com calendário que declare a cobertura, antes de abrir prazo pelo fluxo novo. A retificação preserva os períodos já abertos. O documento importável continua recebendo as declarações da unidade, e a cobertura vem do cadastro. A gravação da `0.0.64` só é habilitada depois da entrega da `0.0.63`. Os registros publicados de referência da `0.0.64` são gerados de novo.

## Emenda 22 (2026-12-22) — exigência de envio na forma `0.0.66`

**Contexto.** A [ADR-0072](0072-correlacao-exigencia-por-id-congelado.md), emenda de 2026-12-22, permite que uma exigência use o arquivo enviado em outra. A versão publicada precisa guardar essa declaração.

**Decisão.** A forma `0.0.66` grava `exigenciaDeEnvioChave` em cada exigência, com nulo quando a exigência recebe o próprio envio. As formas anteriores não têm a chave: continuam sendo lidas como foram publicadas, e a chave nelas é recusada.

**Consequências.** As versões publicadas mantêm a forma, os bytes e o resumo SHA-256. Os registros publicados de referência da forma corrente passam a ter a chave; os de formas anteriores não mudam.

## Emenda 23 (2026-12-24) — a unidade das bancas da etapa na forma `0.0.67`

**Decisão.** A versão publicada guarda, na etapa, a origem, o código, a sigla e o nome da unidade que cuida das bancas, juntos ou nenhum. As formas anteriores são lidas como estão, sem conversão; nelas, vale a unidade da fase. A unidade é reconferida no cadastro antes de congelar.

## Emenda 24 (2026-12-26) — quem recebe o recurso, redesignação e edital dos itens na forma `0.0.68`

**Decisão.** A forma `0.0.68` grava cinco chaves. Em cada banca: `bancaQueJulgaORecurso`, `criterioDeAtribuicaoDoRecurso`, `presidenciaPodeRedesignarAnalise` e `presidenciaPodeRedesignarRecurso`. Na identificação do processo: `tipoDeAtoDeReferenciaDaAnalise`. As cinco são obrigatórias nessa forma, com `null` quando o autor nada declarou; `null` não é «não». As formas anteriores são lidas como foram publicadas, sem as chaves e sem cobrança.

**Consequências.** As versões publicadas mantêm a forma, os bytes e o resumo SHA-256. A exportação omite a chave com `null`.
