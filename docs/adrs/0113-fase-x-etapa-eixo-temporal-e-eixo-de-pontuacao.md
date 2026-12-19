---
status: "accepted"
date: "2026-07-15"
decision-makers:
  - "Tech Lead"
consulted:
  - "CEPS (dono do processo)"
informed:
  - "Equipe Seleção"
  - "Equipe Configuração"
---

# ADR-0113: Fase × Etapa — eixo temporal e eixo de pontuação do processo seletivo

## Contexto e enunciado do problema

O envelope no formato padrão da publicação (ADR-0109) tem 17 blocos; o bloco
`cronogramaFases` é hoje o literal `{"status":"nao_construido"}`
(`SnapshotPublicacaoCanonicalizer.cs:88`). O certame publica sem calendário.

O cadastro de referência já existe e está pronto, sem consumidor:
`Unifesspa.UniPlus.Configuracao.Domain.Entities.TipoFase` nomeia, em domínio
fechado (`TipoFaseCatalogo.Codigos`), as fases do ciclo de vida de um
processo seletivo — inscrição, homologação, avaliação, recursos, resultado,
matrícula… — com `DonoTipico` e `AgrupaEtapas`/`PermiteComplementacao`. Quantas
e quais é o catálogo que diz; esta ADR decide que o vocabulário é fechado, não
o seu conteúdo. O que
falta é o consumidor: `FaseCronograma`, filho do agregado `ProcessoSeletivo`, que
declara o cronograma real de um certame a partir desse vocabulário.

Antes de construir esse consumidor, uma distinção de domínio precisava ser
declarada por escrito, porque o código já a insinuava sem nomeá-la:
`EtapaProcesso` (peso, caráter, nota mínima — o que pontua a nota final) e a fase
do cronograma (período, ordem, dono institucional — o que organiza o tempo do
certame) são eixos diferentes, mas nada impedia confundi-los em código futuro. A
pergunta era: o cadastro de tipos de fase carrega os atributos certos para
sustentar essa distinção, e o relacionamento entre fases (o que precede o quê) é
regra de código ou dado de cadastro?

## Drivers da decisão

- A verificação da publicação não pode ramificar por rótulo de código de fase, dono
  institucional ou tipo de processo (proibição já vigente no projeto,
  `SelecaoSemRamificacaoPorTipoProcesso`).
- Um processo sem prova (SiSU) precisa publicar sem etapa nem fase de avaliação —
  a distinção Fase × Etapa não pode tornar isso impossível.
- A precedência entre fases (ex.: inscrição antes de homologação) muda por
  decisão institucional, não por release do sistema — não pode ser `if` na verificação.
- RN08 (congelamento de parâmetros por edital): o bloco publicado precisa ser
  autossuficiente, sem releitura do cadastro vivo em runtime para fazer as verificações.

## Opções consideradas

- **Fundir Fase e Etapa num único conceito** (a fase pontuada é a mesma fase do
  cronograma), reaproveitando `EtapaProcesso` para carregar também período e
  ordem.
- **Dois eixos distintos, com o cadastro de fases carregando apenas o eixo
  temporal** — a fase organiza o tempo (período, ordem, dono, produção de ato); a
  etapa organiza a nota (peso, caráter); a fase de avaliação apenas *agrupa*
  etapas via um sinalizador.
- **Precedência entre fases como código** (switch/if na verificação por par de códigos)
  versus **precedência como dado de cadastro** lido por um reader.

## Resultado da decisão

**Escolhida:** dois eixos distintos — **Fase** é o eixo temporal
(`FaseCronograma`, Módulo Seleção: período, ordem, dono institucional, origem da
data, ato produzido, regra de recurso); **Etapa** é o eixo de pontuação
(`EtapaProcesso`: peso, caráter, nota mínima). A ligação entre os dois é
bicondicional e vive só no sinalizador `AgrupaEtapas` do cadastro: a fase que
agrupa etapas existe **se e somente se** o processo tem ao menos uma etapa
pontuada — nos dois sentidos, fase de avaliação sem etapa é recusada e etapa sem
fase de avaliação reprova a publicação. Cardinalidades diferentes por design:
Fase é `1..*` (piso derivado da origem dos candidatos, nunca do tipo de
processo); Etapa é `0..*` (processo sem prova não tem etapa — o SiSU publica
liso).

*A Emenda 4 da ADR-0123 admite etapa de conferência.*
<!-- Cláusula ampliada pela Emenda 4 (2026-10-18), no fim deste documento: a regra de recurso também pode ser da etapa. -->

O cadastro `TipoFase` (Configuração, ADR-0056) ganha quatro atributos
declarados, na mesma família de `AgrupaEtapas`/`PermiteComplementacao` que já
existiam: `ProduzResultado` (bool — havendo vagas, o cronograma precisa de ao
menos uma fase que produza resultado), `ResultadoDefinitivo` (bool, implica
`ProduzResultado` — não cabe recurso contra resultado definitivo),
`ColetaInscricao` (bool — decide o piso mínimo quando a origem dos candidatos é
inscrição própria) e `OrigemData` (`NO_EDITAL` | `NA_EXECUCAO` — decide se o período da
fase é obrigatório ou opcional). Nenhum desses atributos é seed: `TipoFase`
permanece 100% CRUD-administrado, e os valores reais das quatorze fases são um
ato operacional pós-deploy via endpoint admin — a mesma política já vigente para
`DonoTipico`/`AgrupaEtapas`/`PermiteComplementacao`.
<!-- Cláusula revogada pela Emenda 1 (2026-09-01), no fim deste documento. -->
<!-- Cláusula ampliada pela Emenda 6 (2026-11-20), no fim deste documento: a ordem entre fases também vale no início da fase. -->

<!-- Duas das seis arestas saíram pela Emenda 7 (2026-11-21), no fim deste documento. -->
A precedência entre fases é **dado de cadastro, não código**: `PrecedenciaFase`
(Configuração, novo cadastro) declara arestas `(AntecessoraCodigo,
SucessoraCodigo, PermiteSobreposicao)`, seed-governado com as seis arestas
estruturais do ciclo — `INSCRICAO→HOMOLOGACAO_INSCRICOES`,
`RESULTADO_PRELIMINAR→RECURSOS`, `RECURSOS→RESULTADO_FINAL`,
`RESULTADO_FINAL→HABILITACAO`, `HABILITACAO→MATRICULA`,
`HETEROIDENTIFICACAO→HOMOLOGACAO_RESULTADO_FINAL` — e um endpoint admin para
acrescentar novas arestas sem deploy. Três guardas protegem o grafo na escrita
(`PrecedenciaFase.Criar`, recebendo o conjunto de arestas vivas como parâmetro —
ADR-0042, domínio não navega/consulta): self-loop, aresta duplicada e qualquer
aresta que feche um ciclo no grafo vigente. A dependência entre fases é
condicional: vale onde as duas fases coexistem no cronograma de um processo — a
ausência de uma fase não é violação, o que preserva a publicação de um
cronograma mínimo (ex.: importação → classificação → habilitação).

**Revisão declarada do `TipoFaseSnapshot`.** O snapshot que o Módulo Seleção
congela por valor (ADR-0061) documentava, até esta ADR, que `AgrupaEtapas` "não
é congelado — é atributo do cadastro vivo". Essa decisão é revista: como a verificação
de avaliação × etapa é bicondicional e o bloco `cronogramaFases` da versão
publicada precisa ser autossuficiente (RN08), ler o cadastro vivo em runtime para
fazer essa verificação violaria o congelamento. `AgrupaEtapas` passa a ser congelado
como qualquer outro atributo do snapshot.

O **critério** que decide o que entra no snapshot é este, e é o que esta ADR
fixa: congela-se todo atributo do cadastro que alguma verificação da publicação
consulta, porque o bloco congelado tem de decidir sozinho. Atributo que nenhuma
verificação consulta fica no cadastro vivo. **A lista concreta é do record**
`TipoFaseSnapshot`, que é a fonte autoritativa e muda com o conjunto de
verificações — enumerá-la aqui só criaria uma segunda versão para envelhecer.

A substituição da regra `RECURSO-MULTI-INSTANCIA` por
`RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO` no catálogo `regras_do_catalogo` é decisão e escopo da
ADR-0112/#854, não desta ADR — aqui apenas se registra que `FaseCronograma`
referencia a regra corrigida por símbolo (`RegraPrazoRecursoCodigo.AncoradoEmAto`),
nunca por literal solto.

## Consequências

### Positivas

- A verificação da publicação nunca precisa saber o nome de uma fase, de um dono
  institucional ou de um tipo de processo — toda decisão lê um atributo
  declarado, seja do cadastro (`TipoFase`, `PrecedenciaFase`) seja do
  processo (`OrigemCandidatos`).
- Um processo sem prova (SiSU) e um processo com prova (PS regular) publicam pela
  mesma máquina de regras, sem ramo especial — a prova de indistinguibilidade é
  testável (mesma configuração, tipos diferentes, mesmo veredicto).
- Acrescentar uma aresta de precedência ou popular um atributo novo de fase é
  edição de cadastro, não deploy — CEPS/CRCA operam sem depender de release.

### Negativas

- Dois cadastros novos em Configuração (`PrecedenciaFase`) e quatro colunas novas
  em `tipos_de_fase` aumentam a superfície de configuração que precisa ser
  populada corretamente antes de qualquer processo real publicar — erro de
  cadastro é possível (mitigado por CHECKs de banco e pela factory de domínio).
- A revisão do `TipoFaseSnapshot` (passar a congelar `AgrupaEtapas`) é uma
  mudança de contrato do snapshot antes de qualquer consumidor real existir —
  aceitável precisamente porque, confirmado nesta story, nenhum ambiente tem
  `TipoFase` nem `VersaoConfiguracao` populadas com o formato antigo.

### Neutras

- `tipo_janela` (prazo-limite × intervalo × data única × sem data) e o
  des-parqueamento de `IMPORTACAO`/`CONFIRMACAO_INTERESSE` no catálogo de
  quatorze fases ficam fora de escopo desta ADR — nenhum critério de aceite dela
  depende, e o par `Inicio`/`Fim` nullable já cobre o MVP via `OrigemData`.

## Confirmação

- Testes de domínio: `TipoFaseTests.Criar_OrigemDataInvalida_Falha`
  e a suíte `PrecedenciaFaseTests` (self-loop, aresta duplicada, ciclo
  direto e transitivo).
- Teste de integração `PrecedenciaFasePersistenceTests.Seed_MaterializaArestasCanonicas`
  (CA-05): o seed materializa as seis arestas e o `IPrecedenciaFaseReader` as
  devolve.
- CHECKs de banco espelhando as guardas de domínio (defesa em profundidade):
  `ck_tipos_de_fase_codigo_do_vocabulario`, `ck_tipos_de_fase_origem_data`,
  `ck_precedencias_entre_fases_sem_self_loop`, `ck_precedencias_entre_fases_antecessora_do_vocabulario`,
  `ck_precedencias_entre_fases_sucessora_do_vocabulario`.
- O consumo do grafo pela verificação de `FaseCronograma` (bicondicional Fase × Etapa,
  piso mínimo por `OrigemCandidatos`, precedência sem ramificação por tipo) é
  escopo de PR posterior sobre o Módulo Seleção; esta ADR fixa o contrato de
  dados que ele consome.

## Prós e contras das opções

### Fundir Fase e Etapa num único conceito

- Bom, porque evitaria um segundo agregado filho de `ProcessoSeletivo`.
- Ruim, porque a cardinalidade diverge por natureza (`1..*` vs `0..*`) e um
  processo sem prova precisaria de um caso especial para não ter "etapa" — a
  fusão reintroduziria a ramificação por tipo que o projeto proíbe.

### Dois eixos distintos, cadastro de fases só com o eixo temporal

- Bom, porque cada eixo evolui independente e a bicondicional fica um invariante
  simples e testável nos dois sentidos.
- Ruim, porque exige manter dois agregados filhos sincronizados por um
  sinalizador (`AgrupaEtapas`) em vez de um campo direto — mitigado pelos guard
  rails já existentes (CA-14/CA-15 da story #851).

### Precedência entre fases como código

- Bom, porque seria mais simples de ler numa primeira leitura da verificação.
- Ruim, porque qualquer novo par de precedência exigiria deploy, e o histórico do
  projeto já mostrou (ADR-0056, ADR-0111) que vocabulário institucional pertence
  a cadastro, não a `switch`.

## Emenda 1 (2026-09-01) — o tipo de fase passa a nascer semeado

A decisão original determinou que `TipoFase` permanece 100% CRUD-administrado, e que os valores
reais das fases são ato operacional pós-deploy via endpoint admin — a mesma política de
`DonoTipico`/`AgrupaEtapas`/`PermiteComplementacao`. **Essa cláusula é revogada.**

### O que a prática mostrou

A mesma decisão tornou `PrecedenciaFase` seed-governada, com as seis arestas estruturais nascendo
por `HasData`. O resultado é que **as arestas do grafo nasciam semeadas e os vértices não**: toda
base migrada tinha seis precedências apontando para fases que só existiam se alguém rodasse a carga
por API. Nenhuma constraint impede — os CHECK de `precedencias_entre_fases` conferem o código contra o
vocabulário fechado, não contra a existência da linha em `tipos_de_fase`.

O custo apareceu ao promover a `v0.12.0`: o código da solicitação de isenção entrou no vocabulário
e a fase não existia em homologação, porque aquela migration relaxa as CHECK constraints e nada
mais. O ambiente ficou com um vocabulário que aceita quinze códigos e um cadastro com quatorze
registros, nenhum deles com os sinalizadores corretos — a carga por API omitira as booleanas.

### O critério que decide

[ADR-0062](0062-seed-de-catalogos-via-newman-e-endpoints-admin.md), Emenda 2: **`HasData` é para o
que não precisa de blame; endpoint admin é para o que exige registro de quem fez a operação.**

As quinze fases existem porque o ciclo do certame as tem, não porque alguém as escolheu. Não há
autor a registrar, e `created_by` nulo é a marca honesta disso — não a lacuna de auditoria que a
decisão original quis evitar.

### O que muda

- `TipoFase` passa a nascer semeada com as quinze fases, por migration escrita à mão com
  `INSERT … ON CONFLICT DO NOTHING` — o cadastro é administrável e um ambiente pode já ter a fase
  viva ocupando o código.
- A migration **não emite `UPDATE` nem `DELETE`**: alterar ou remover linha existente continua sendo
  ato administrativo, com autor. O `Down` apaga apenas o que o seed criou e ninguém editou.

### O que permanece válido

Tudo o mais: o eixo temporal da fase e o de pontuação da etapa, o vocabulário fechado, os
sinalizadores e o que cada um decide, e a natureza de cadastro de `PrecedenciaFase`. O CRUD admin
continua disponível — e é o único caminho para editar nome, descrição e base legal, que são o que
de fato se administra numa fase.

A contagem também mudou: são **quinze** fases desde que a solicitação de isenção entrou no
vocabulário, não quatorze.

## Emenda 2 (2026-09-07) — o que a fase publica sai do cadastro, e o snapshot encolhe para oito campos

A Emenda 1 e o corpo desta ADR descrevem o `TipoFaseSnapshot` como tendo **nove campos**, resultado da revisão que passou a congelar `AgrupaEtapas`. **São oito hoje**, e a lista enumerada naquela seção está defasada em dois pontos: dois campos saíram e um entrou.

A forma vigente é:

```text
(OrigemId, Codigo, DonoTipico, AgrupaEtapas, PermiteComplementacao,
 ColetaInscricao, ColetaSolicitacaoIsencao, OrigemData)
```

`ColetaSolicitacaoIsencao` entrou com o trabalho do período de solicitação de isenção. `ProduzResultado` e `ResultadoDefinitivo` saíram, e é disso que esta emenda trata.

### O que mudou

`ProduzResultado` e `ResultadoDefinitivo` deixaram de ser atributos do cadastro de tipos de fase, e por consequência saíram do snapshot que o espelha. O par tinha virado **segunda fonte de verdade**: o cadastro afirmava que uma fase produz resultado não definitivo, enquanto o operador podia declarar, no edital dele, que aquela mesma fase publica preliminar **e** definitiva. Entre um cadastro genérico e a declaração de quem monta o certame, a segunda vence.

### Para onde a informação foi

O que os dois booleanos diziam passou a ser declarado na **fase do cronograma do processo**, como uma coleção de produtos publicados — cada um com o código de um tipo de ato e um papel: `PRELIMINAR`, `DEFINITIVO`, ou ausente quando o ato não é resultado. `ProduzResultado` sobrevive na fase do cronograma como propriedade **derivada** dessa coleção, não como cópia do cadastro.

A informação, portanto, continua congelada — e o bloco `cronogramaFases` da versão publicada segue autossuficiente, que é o invariante que a revisão do `AgrupaEtapas` protegia.

### O consumidor futuro enxerga mais, não menos

Uma fase que publica gabarito definitivo ao lado de resultado preliminar era **inexprimível** com um par de booleanos por fase. Com a coleção de produtos, é. Classificação e ingresso lerão o papel **por ato publicado**, não um sinalizador por fase.

### O que permanece válido

A decisão principal desta ADR — dois eixos distintos, fase no eixo temporal e etapa no eixo de pontuação — não muda. A revisão do `AgrupaEtapas` da Emenda 1 tampouco: ela segue congelado, pela mesma razão.

**O `TipoFaseSnapshot` permanece**, e não é código morto a remover. Ele é o contrato tipado de um bloco que **já é congelado**: a fase do cronograma no envelope carrega exatamente os mesmos oito atributos. A ausência de consumidor no código é o estado esperado — esta ADR já registrava que a revisão do contrato foi feita "antes de qualquer consumidor real existir", e os consumidores chegam com os trabalhos de classificação e ingresso.

## Emenda 3 (2026-09-07) — a ADR para de enumerar o que o código já declara

Esta ADR carregava duas listas concretas que envelheceram sem que ninguém percebesse: a contagem dos tipos de fase, escrita como "quatorze" quando o catálogo tem outro número; e os campos do `TipoFaseSnapshot`, enumerados um a um e já defasados em dois pontos independentes — um campo entrou com o trabalho do período de solicitação de isenção, e outros dois saíram quando produção e definitividade de resultado deixaram o cadastro de tipos de fase.

**A correção não é atualizar os números.** Se fosse, eles voltariam a divergir na próxima mudança, e cada alteração de código passaria a exigir emenda de ADR — sinal de que o documento está registrando implementação, não decisão.

O que esta emenda faz é retirar as duas enumerações e deixar no lugar o **critério**, que é o que não muda:

- **Tipos de fase** — esta ADR decide que o vocabulário é **fechado**. Quantas fases existem e quais são é conteúdo do catálogo, e o catálogo é a fonte.
- **Snapshot** — esta ADR decide **o que justifica congelar**: todo atributo do cadastro que alguma verificação da publicação consulta, porque o bloco congelado tem de decidir sozinho (RN08). A lista concreta é do record `TipoFaseSnapshot`, e muda junto com o conjunto de verificações.

### O que motivou a revisão

A remoção de `ProduzResultado` e `ResultadoDefinitivo` do cadastro de tipos de fase. O par tinha virado segunda fonte de verdade: o cadastro afirmava que uma fase produz resultado não definitivo, enquanto o operador podia declarar, no edital dele, que a mesma fase publica preliminar **e** definitiva. Entre um cadastro genérico e a declaração de quem monta o certame, a segunda vence.

O que os dois booleanos diziam passou a ser declarado na **fase do cronograma do processo**, como a coleção de atos que ela publica, com um papel por ato — preliminar, definitivo, ou nenhum quando o ato não é resultado. A informação segue congelada, e o bloco `cronogramaFases` segue autossuficiente, que é o invariante protegido pela revisão do `AgrupaEtapas`.

O consumidor futuro enxerga **mais**, não menos: uma fase que publica gabarito definitivo ao lado de resultado preliminar era inexprimível com dois booleanos por fase.

### O que permanece

A decisão principal — dois eixos distintos, fase no eixo temporal e etapa no eixo de pontuação — e a revisão do `AgrupaEtapas` da Emenda 1.

O `TipoFaseSnapshot` **permanece e não é código morto a remover**. Ele é o contrato tipado de um bloco que já é congelado, e a ausência de consumidor é o estado que esta ADR previa ao revisar o contrato "antes de qualquer consumidor real existir" — os consumidores chegam com os trabalhos de classificação e ingresso.

## Emenda 4 (2026-10-18) — o recurso deixa de ser exclusivo da fase

Esta ADR atribuía a regra de recurso à fase e deixava à etapa só peso, caráter e nota mínima. Cada prova ou procedimento tem o seu resultado e o seu público, como na habilitação em etapas para públicos diferentes, e por isso a etapa também publica atos e abre períodos de recurso próprios. O código já fazia assim; a emenda registra a decisão.

A regra de recurso passa a poder morar na fase **ou** na etapa. A decisão, com os eventos que iniciam o prazo, a regra da etapa com nota do ENEM e a declaração de instância superior por período, é da [ADR-0145](0145-recurso-por-etapa.md). A separação dos dois eixos permanece. A etapa já tem período temporal próprio (início e fim) e parecer; esta emenda diz só que a regra de recurso também pode ser da etapa, e que o instante em que o prazo corre vem do ato que ela publica ou da ciência do candidato.

A segunda seção "Emenda 2" foi renumerada para "Emenda 3" em 2026-10-18, para desfazer a numeração duplicada.

## Emenda 5 (2026-11-15) — a fase de homologação das inscrições passa a se chamar `HOMOLOGACAO_INSCRICOES`

O tipo de fase chamado `HOMOLOGACAO` homologa as inscrições, e o cadastro já tem outra fase de homologação, a do resultado final (`HOMOLOGACAO_RESULTADO_FINAL`). O nome sem qualificação não diz de qual das duas se trata e convida a regra a tratá-las como a mesma coisa. O código passa a ser `HOMOLOGACAO_INSCRICOES`, o mesmo que já nomeia o tipo de ato da homologação das inscrições.

A mudança é de nome, não de comportamento: a precedência `INSCRICAO` antes da homologação, o agrupamento de etapas e a complementação permitida continuam como estavam, com o código novo. Não há dado a migrar: a migration única é gerada de novo com o catálogo semeado já com o código novo, e o código antigo deixa de ser válido, de modo que o cadastro de fases o recusa.

## Emenda 6 (2026-11-20) — a ordem entre fases vale no início da fase

A ordem entre fases, conferida na publicação do cronograma contra a precedência de cadastro desta ADR, passa a ter efeito também quando a fase começa. A [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md) decide: a fase só começa no primeiro fato que pode iniciá-la, a data ou o primeiro ato, quando as condições aplicáveis valem: a fase anterior está concluída, isto é, com todos os seus definitivos próprios publicados, e nenhuma suspensão por efeito suspensivo a bloqueia. A primeira condição é dispensada só nas fases de períodos sobrepostos; a anterior que não publica definitivo conta como concluída no fim do seu período, inclusive prorrogado ou segurado, desde que a fase tenha começado: a que não começou não se conclui pelo fim do período e aguarda a prorrogação, mesmo que a última condição de início deixe de valer. A fase começa no maior entre esse primeiro fato e os instantes das condições aplicáveis: a publicação do definitivo da anterior e o fim da suspensão. A conferência de suspensão ativa entra com a api#1120, conforme a emenda de 18/12/2026 da ADR-0177.

"Fase anterior" é a imediatamente anterior na ordem do cronograma, no cronograma publicado; havendo várias marcadas para acontecer ao mesmo tempo, a fase espera todas, cada uma com os definitivos que declara publicar ou, se não publica definitivo, encerrada. O cadastro de precedência não é consultado depois da publicação, salvo na retificação que altera o cronograma, em que a precedência é reconferida sobre o cadastro vigente.

**As fases que acontecem ao mesmo tempo são declaradas pelo edital.** Cada fase do cronograma pode trazer a marca opcional "no mesmo momento da anterior"; a posição na lista continua sendo a ordem. Só acontece ao mesmo tempo o que o edital marcar: sai a regra automática que punha a solicitação de isenção para acontecer ao mesmo tempo que a inscrição. Fases ligadas por precedência não podem ser marcadas para acontecer ao mesmo tempo, e a primeira fase não pode ter a marca; a publicação recusa a marca nesses casos. A fase sem resultado definitivo precisa ter data final no cronograma, sem a qual a publicação é recusada com orientação.

Há uma exceção à primeira condição: as **fases de períodos sobrepostos** no cronograma publicado, o que só é possível onde a precedência permite a sobreposição. A sobreposição de datas só dispensa a espera pelo definitivo: a fase posterior na ordem do cronograma, com datas sobrepostas, continua sujeita à suspensão. Isso não se confunde com a marca "no mesmo momento da anterior", que define a ordem: a fase marcada junto com a origem não é posterior a ela, e a suspensão nascida na origem não a alcança.

**Cada fase publica o próprio definitivo.** O ciclo de recurso da fase, do preliminar ao definitivo, fecha dentro dela, como na etapa. Deixa de existir a fase que publica o definitivo de outra, a fase concluinte do ciclo. Cada resultado preliminar da fase tem, na mesma fase, o definitivo correspondente, do mesmo lugar e do mesmo tipo de ato, nos papéis complementares de preliminar e de definitivo da publicação prevista da fase. Quem precisa de uma fase no meio do ciclo estende o período da fase de origem até o definitivo e declara sobreposta a fase do meio. O resto desta ADR permanece.

## Emenda 7 (2026-11-21) — as fases de resultado preliminar e de recursos deixam de existir, e duas arestas saem

Cada fase que publica resultado preliminar publica, nela mesma, o resultado definitivo do mesmo tipo de ato, e o recurso corre dentro da fase, como decide a [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md). Os tipos de fase `RESULTADO_PRELIMINAR` e `RECURSOS` perdem a razão de existir e saem do catálogo semeado.

Com elas saem as duas arestas de precedência que as ligavam, `RESULTADO_PRELIMINAR→RECURSOS` e `RECURSOS→RESULTADO_FINAL`. O seed de precedência passa a ter quatro arestas: `INSCRICAO→HOMOLOGACAO_INSCRICOES`, `RESULTADO_FINAL→HABILITACAO`, `HABILITACAO→MATRICULA` e `HETEROIDENTIFICACAO→HOMOLOGACAO_RESULTADO_FINAL`. O resto desta ADR não muda: dois eixos distintos, a precedência como dado de cadastro e o agrupamento de etapas.

Não há dado a migrar: a migration única é gerada de novo com o catálogo e as arestas já na forma nova, e os dois códigos deixam de ser válidos, de modo que o cadastro de fases os recusa.

## Emenda 8 (2026-12-18) — a etapa de nota do ENEM numa fase própria de importação das notas do INEP

**Contexto.** A importação das notas do INEP deixa de depender da homologação das inscrições (decisão do líder técnico de 18/12/2026, [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md), Emenda 20). Uma etapa de nota pode, portanto, ocorrer numa fase de operação própria, a fase «Importação das notas do INEP», antes da classificação, como no PSR e na Medicina de 2027.

**Decisão.** O tipo de fase admitido para a importação das notas do INEP tem `AgrupaEtapas` falso. A necessidade da banca e a relação com a homologação das inscrições vêm da etapa de nota e da condição declarada, e não do tipo da fase.

**Consequências.** Conserva-se a regra de agrupamento da fase de Avaliação. Nenhuma precedência global é criada só para esses editais: a ordem entre as fases continua a do cronograma publicado (Emenda 6).

## Mais informações

- ADR-0056 — Módulo Configuração e read-side cross-módulo via `IXxxReader`.
- ADR-0061 — Referência cross-módulo via snapshot-copy (não FK).
- ADR-0042 — Repository + UoW obrigatórios; domínio não navega/consulta.
- ADR-0100/ADR-0109 — Canonicalização e envelope do congelamento (RN08).
- ADR-0111/ADR-0112 — Precedentes de catálogo seed-governado em Configuração.
- RN08 — Congelamento de parâmetros por edital.
- UNI-REQ-0064 — Tipos de fase e tipos de banca.
- Issue #851 — Cronograma de Fases do Processo Seletivo.
- Emendada pela [ADR-0158](0158-recurso-quem-recorre-ciclo-banca-e-decisoes.md): a regra de recurso da fase também declara quem pode recorrer e exige banca de análise de recursos.
- Emendada pela [ADR-0177](0177-efeito-suspensivo-por-periodo-segunda-instancia-e-guarda-da-vaga.md): a ordem entre fases vale no início da fase; fases de períodos sobrepostos são as que dispensam a espera, e cada fase publica o próprio definitivo.
- [ADR-0159](0159-acao-interna-da-fase-decidida-na-unidade-responsavel-pela-fase.md) — o dono institucional da fase é a unidade em que a ação interna da fase é decidida.
