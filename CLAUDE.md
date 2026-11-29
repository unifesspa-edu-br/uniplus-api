# CLAUDE.md — UniPlus API

## Stack e versões

- **Runtime:** .NET 10 / C# 14
- **ORM:** Entity Framework Core 10 (Npgsql)
- **Banco de dados:** PostgreSQL 18
- **Mensageria:** Apache Kafka 4.2 (KRaft)
- **Cache:** Redis 8
- **Storage:** MinIO (S3-compatible)
- **Autenticação:** Keycloak 26.7 (Gov.br) — imagem composta `ghcr.io/unifesspa-edu-br/uniplus-keycloak:26.7.2` (base `26.7.2` + JAR `cpf-matcher` embutido). Não é Keycloak vanilla. Detalhes em [`docker/keycloak/README.md`](docker/keycloak/README.md#imagem-do-keycloak)
- **CQRS/messaging:** Wolverine 5.x ([ADR-0003](docs/adrs/0003-wolverine-como-backbone-cqrs.md)) — abstrações `ICommandBus` e `IQueryBus` em `Application.Abstractions/Messaging`. Validação e logging do pipeline aplicados como middleware Wolverine — validação via `UseFluentValidation` (pacote `WolverineFx.FluentValidation`) e logging via `WolverineLoggingMiddleware`, configurados em `Infrastructure.Core/Messaging/Middleware/MessagingMiddlewarePolicies`. Outbox transacional sobre EF Core / PostgreSQL ([ADR-0004](docs/adrs/0004-outbox-transacional-via-wolverine.md)); drenagem de domain events via cascading messages ([ADR-0005](docs/adrs/0005-cascading-messages-para-drenagem-de-domain-events.md)).
- **Validação:** FluentValidation 12
- **Logging:** Serilog 10
- **Observabilidade:** OpenTelemetry
- **Testes:** xUnit, AwesomeAssertions, NSubstitute, Bogus, Testcontainers, ArchUnitNET (pacote `TngTech.ArchUnitNET`) — fork comunitário Apache-2.0 do Fluent Assertions ([ADR-0021](docs/adrs/0021-adocao-awesomeassertions-como-biblioteca-de-assertions.md))

## Estrutura do projeto

```
src/
├── shared/                          → Código compartilhado entre módulos
│   ├── Unifesspa.UniPlus.SharedKernel/       → Value objects, entidade base, Result pattern
│   └── Unifesspa.UniPlus.Infrastructure.Common/ → Kafka, Redis, MinIO, Serilog, health checks
├── selecao/                         → Módulo Seleção (editais, inscrições, classificação)
│   ├── Unifesspa.UniPlus.Selecao.Domain/
│   ├── Unifesspa.UniPlus.Selecao.Application/
│   ├── Unifesspa.UniPlus.Selecao.Infrastructure/
│   └── Unifesspa.UniPlus.Selecao.API/
└── ingresso/                        → Módulo Ingresso (chamadas, convocações, matrículas)
    ├── Unifesspa.UniPlus.Ingresso.Domain/
    ├── Unifesspa.UniPlus.Ingresso.Application/
    ├── Unifesspa.UniPlus.Ingresso.Infrastructure/
    └── Unifesspa.UniPlus.Ingresso.API/
tests/                               → Testes unitários, integração e arquitetura
```

## Namespace

`Unifesspa.UniPlus.{Modulo}.{Camada}`

Exemplos:
- `Unifesspa.UniPlus.SharedKernel.Domain.Entities`
- `Unifesspa.UniPlus.Selecao.Application.Commands.Editais`
- `Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence`

## Regras de dependência (Clean Architecture)

```
Domain          → SharedKernel (somente)
Application     → Domain, SharedKernel
Infrastructure  → Application, Domain, SharedKernel, Infrastructure.Common
API             → Application, Infrastructure (apenas para DI registration)
```

Domain NUNCA depende de Application, Infrastructure ou API.
Application NUNCA depende de Infrastructure ou API.

## Padrões obrigatórios

- **Soft delete opt-in** via `ISoftDeletable` (issue #629): só entidades que precisam de exclusão lógica derivam de `SoftDeletableEntity` (`EntityBase, ISoftDeletable`) e carregam `IsDeleted`/`DeletedAt`/`DeletedBy`. `EntityBase` = identidade + timestamps + domain events, sem soft-delete. O filtro `!IsDeleted` é aplicado por convenção, uma vez, na composição do modelo do contexto único (`ComposicaoDoModelo`, via `AplicarFiltroGlobalSoftDelete`) — **não** usar `HasQueryFilter` manual. Entidades sem exclusão lógica ficam em `EntityBase` puro (ex.: histórico interno de agregado `UnidadeIdentificadorHistorico`); **evidência forense append-only** usa `IForensicEntity` ([ADR-0063](docs/adrs/0063-entidades-forensics-isentas-de-soft-delete.md)), que é mutuamente exclusivo com `EntityBase` (ex.: `ObrigatoriedadeLegalHistorico`).
- **PII masking** em logs: CPF `***.999.999-**` (padrão CGU/IN Unifesspa, Parecer DPO 002/2026 — oculta 3 primeiros dígitos e verificadores), nunca logar dados sensíveis — aplicado automaticamente pelo `PiiMaskingEnricher` (registrado no pipeline Serilog via `ConfigurarSerilog`) a todas as propriedades estruturadas, inclusive aninhadas (`StructureValue`, `SequenceValue`, `DictionaryValue`)
- **Result pattern** para retorno de operações: `Result<T>` com `DomainError`
- **CQRS** via Wolverine: commands escritos via `ICommandBus.Send`, queries via `IQueryBus.Send` (handlers convention-based, classes static) ou diretamente via repositório quando a leitura for trivial. Validação e logging são aplicados pelo middleware Wolverine — handlers nunca invocam validator manualmente. Slice de referência: o slice `Edital` usado historicamente foi removido (#782 — agregado legado); reescrita com um slice vivo (`ProcessoSeletivo`) está planejada para a T4 (#785). Domain events (`AddDomainEvent` em `EntityBase`) são drenados via cascading messages explícitas ([ADR-0005](docs/adrs/0005-cascading-messages-para-drenagem-de-domain-events.md)): o handler retorna `(Result, IEnumerable<object>)` contendo `entidade.DequeueDomainEvents().Cast<object>()`, e o Wolverine instala os envelopes no outbox dentro da `IEnvelopeTransaction` ativa, garantindo atomicidade write+evento. **Invariante:** `PublishDomainEventsFromEntityFrameworkCore` está desabilitado por configuração — não há scraper EF varrendo `EntityBase.DomainEvents` ao final da transação. Eventos só são entregues ao bus quando o handler os retorna explicitamente; um handler que muta entidade e retorna apenas `Result` deixa os eventos acumulados sem nunca despachá-los.
  - **Codegen do Wolverine — opt-in de service location (ADR-0098):** um handler (`Handle` convention-based) que injeta um concreto `internal` — `Repository` ou `Reader` cross-módulo (`I{Xxx}Reader`, ADR-0056) — exige `opts.CodeGeneration.AlwaysUseServiceLocationFor<TInterface>()` no `{Modulo}CodegenRegistration` (composto pelo host). A unidade de trabalho é a exceção: o `IUnitOfWork` é único para os módulos internos e a opção dele vive uma vez só em `MonolitoCodegenRegistration`, no projeto de composição. É o **padrão estabelecido**, não workaround: o codegen gera o call site em compile-time sob `ServiceLocationPolicy.NotAllowed` e recusa `new` de um tipo não-público. Adicionar o opt-in **no mesmo commit** do handler — não esperar o `InvalidServiceLocationException` (HTTP 500) da suíte de integração, que os testes unitários com mock não pegam. Registrar na interface **realmente injetada no handler** (a porta), não em `ICommandBus` genérico.
  - **Conflito de concorrência otimista em handler que muta agregado com xmin ([ADR-0119](docs/adrs/0119-padrao-concorrencia-otimista-handlers-wolverine.md)):** o padrão depende de o endpoint ter `[RequiresIdempotencyKey]` ou não.
    - **Sem `[RequiresIdempotencyKey]`** (ex.: `DELETE`): o handler **não captura** `DbUpdateConcurrencyException` — deixa propagar. O `GlobalExceptionMiddleware` mapeia centralmente para 409 (`uniplus.concorrencia.conflito`), um único lugar para todo o monólito.
    - **Com `[RequiresIdempotencyKey]`:** o handler **continua capturando** `DbUpdateConcurrencyException` localmente e chamando `unitOfWork.DescartarAlteracoesNaoSalvas()` (`ChangeTracker.Clear()`) antes de devolver `Result.Failure` — deixar propagar corrompe o cache de idempotência, porque `IdempotencyFilter` não verifica `ResourceExecutedContext.Exception` antes de cachear a resposta (issue de correção própria, não resolvida ainda).
    - Sem exceção capturada (`AutoApplyTransactions`, ADR-0004) faz o Wolverine chamar `SaveChangesAsync` de novo no `DbContext` do escopo DEPOIS que o handler retorna — se o handler capturou e não descartou o rastreamento, a mesma exceção estoura de novo FORA do catch (500 em vez de 409). Deixar propagar sem captura evita esse segundo `SaveChangesAsync` por completo (empiricamente comprovado na ADR-0119) — por isso é o padrão preferido quando idempotência não impede.
- **Value objects** para dados de domínio: `Cpf`, `Email`, `NomeSocial`, `NotaFinal`
- **Factory methods** com construtores privados em todas as entidades
- **Sealed classes** por padrão (exceto bases abstratas)
- **File-scoped namespaces** em todos os arquivos .cs
- **ConfigureAwait(false)** em awaits de código de biblioteca
- **TreatWarningsAsErrors** habilitado globalmente
- **Logging com `[LoggerMessage]` source generator** — nunca usar `_logger.LogInformation(...)` e similares diretamente (ver seção abaixo)

## Logging de alta performance — `[LoggerMessage]` source generator

**Regra obrigatória:** toda chamada a `ILogger` deve passar por um método `partial` decorado com `[LoggerMessage]`. Chamadas diretas a `_logger.LogInformation`, `_logger.LogWarning`, etc. são **proibidas** — o analisador `CA1848` trata isso como erro por causa do `TreatWarningsAsErrors`.

### Por que

O source generator de `[LoggerMessage]` (.NET 6+) gera código que:

1. **Evita avaliação de argumentos quando o log level está desativado** — o `IsEnabled(LogLevel.X)` é chamado antes de tocar nos parâmetros. Com `_logger.LogInformation("valor {V}", ObterValor())`, o `ObterValor()` executa sempre, mesmo quando `Information` está desligado em produção.
2. **Elimina boxing de value types** (structs, ints, longs, DateTimeOffset, etc.).
3. **Parseia o message template uma única vez**, na compilação — não a cada chamada.
4. **Zero alocações temporárias** para o array `params object[]` das extensões padrão.

### Padrão idiomático

Classe `partial`, método `private static partial void Log{Ação}` no fim da classe, `ILogger` como primeiro parâmetro:

```csharp
public sealed partial class EditalLogger(ILogger<EditalLogger> logger)
{
    public void RegistrarPublicacao(Guid editalId)
    {
        LogPublicando(logger, editalId);   // chamada idiomática (gerada em compile time)
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Publicando edital {EditalId}")]
    private static partial void LogPublicando(ILogger logger, Guid editalId);
}
```

> O exemplo usa nome neutro de propósito — não é um handler Wolverine. Handlers seguem a convenção do framework (método `Handle` com o tipo do command como primeiro parâmetro); o padrão `[LoggerMessage]` aqui aplica-se a qualquer classe que precise de logging estruturado.

### Convenções de estilo

- **Método é `private static partial void`** — `static` aproveita-se do fato de `ILogger` vir como parâmetro, evitando captura de `this`.
- **Nome começa com `Log`** seguido do verbo/ação (`LogProcessando`, `LogConcluido`, `LogValidationError`).
- **Placeholders em `{PascalCase}`** batendo com o nome do parâmetro. O Serilog e os enrichers (ex.: `PiiMaskingEnricher`) usam esses nomes como chave estruturada.
- **`Exception` sempre como último parâmetro** quando presente — o source generator reconhece e emite no `LogEvent.Exception` sem precisar `{Exception}` no template.
- **`EventId` opcional** — incluir apenas se houver consumidor que filtra por ID (raro no Uni+). Se omitido, o gerador atribui um automaticamente.

### Casos especiais — `SkipEnabledCheck`

Quando o argumento passado ao log envolver computação cara (ex.: serialização de DTO, formatação complexa), usar `SkipEnabledCheck = true` + guarda manual `IsEnabled` no call site para evitar também a avaliação do argumento **na chamada**:

```csharp
public void RegistrarResultado(ResultadoInscricao resultado)
{
    if (_logger.IsEnabled(LogLevel.Debug))
    {
        string snapshot = JsonSerializer.Serialize(resultado);   // só executa se Debug está ligado
        LogResultadoDetalhado(_logger, snapshot);
    }
}

[LoggerMessage(Level = LogLevel.Debug, Message = "Resultado detalhado: {Snapshot}", SkipEnabledCheck = true)]
private static partial void LogResultadoDetalhado(ILogger logger, string snapshot);
```

Sem `SkipEnabledCheck`, o source generator sempre gera a guarda internamente — mas a `JsonSerializer.Serialize(resultado)` executa antes da chamada do método, no call site, antes da guarda. Esse é o cenário que o analisador `CA1873` (Avoid potentially expensive logging) sinaliza.

### Referências

- [CA1848 — Use the LoggerMessage delegates](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1848)
- [CA1873 — Avoid potentially expensive logging](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1873)
- [Compile-time logging source generation](https://learn.microsoft.com/dotnet/core/extensions/logging/source-generation)
- Exemplos no projeto: `src/*/API/Middleware/GlobalExceptionMiddleware.cs`, `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Middleware/RequestLoggingMiddleware.cs`

## Supressão de análise de código

`AnalysisLevel=latest-recommended` + `TreatWarningsAsErrors` — política registrada na [ADR-0117](docs/adrs/0117-politica-de-analise-estatica-e-supressao.md), emendada pela [ADR-0160](docs/adrs/0160-supressao-de-aviso-do-analisador-proibida.md). Regras extras de valor que o `recommended` não liga por padrão são religadas por opt-in nomeado no `.editorconfig` (ex.: `CA1062`); regras que não se aplicam ao projeto são desligadas ali com justificativa (ex.: `CA1000` para o `Result<T>`).

**Supressão de aviso é proibida** (ADR-0160): o aviso se corrige no código. Quando o analisador revela design ruim (ex.: `bool?` usado como três estados), o design é refeito. Investigar a causa raiz: o aviso pode apontar naming, dependência invertida ou responsabilidade misturada.

| Situação | Mecanismo |
|---|---|
| A regra não se aplica ao projeto inteiro ou a uma camada inteira (código com o mesmo papel, como testes, controllers ou configuração do EF, selecionado por glob de caminho) (é decisão, não exceção) | `.editorconfig`: `severity = none` (global) ou glob de caminho da camada + comentário com o porquê |
| O aviso aponta um símbolo ou uma linha | corrigir o código; **nunca** `[SuppressMessage]`, `GlobalSuppressions.cs`, `#pragma warning disable` ou `<NoWarn>` |
| Código gerado (migrations EF) | não suprimir manualmente — o tool já emite as supressões |

Seção de `.editorconfig` que isenta um arquivo ou um tipo específico, e não uma camada inteira, é supressão disfarçada e também é proibida. As supressões por símbolo que ainda existem (`[SuppressMessage]` de CA1515/CA1812 nos handlers, `GlobalSuppressions.cs`, `#pragma` de `CA1873`) são dívida a pagar por módulo, não exemplo a seguir.

Métricas de qualidade (método até 15 linhas pela MA0051, arquivo até 400 linhas com código pela S104, parâmetros pela S107, complexidade pela S3776 e pela S1541, código feito só para caber na métrica), medidas pelos analisadores em produção e teste, menos a S1541, que não roda em projeto de teste ([ADR-0161](docs/adrs/0161-metricas-medidas-pelos-analisadores.md)): `CONTRIBUTING.md` § Métricas de qualidade. O número que vale é o do aviso. Código que se explica, comentários e documentação XML: `CONTRIBUTING.md` § Código que se explica.

Docs: [ADR-0117](docs/adrs/0117-politica-de-analise-estatica-e-supressao.md), [ADR-0160](docs/adrs/0160-supressao-de-aviso-do-analisador-proibida.md), [editorconfig](https://learn.microsoft.com/dotnet/fundamentals/code-analysis/configuration-files).

## Comandos úteis

```bash
# Build completo
dotnet build UniPlus.slnx

# Testes
dotnet test UniPlus.slnx

# Testes de arquitetura apenas
dotnet test tests/Unifesspa.UniPlus.Selecao.ArchTests
dotnet test tests/Unifesspa.UniPlus.Ingresso.ArchTests

# Ambiente local pronto: infra + verificador de arquivos + API + Keycloak configurado + gestores de acessos
# instalados. Idempotente. Todos os valores (inclusive as portas) vêm do docker/.env.
cp docker/.env.example docker/.env
(cd docker && docker compose up --build)

# Só a infraestrutura local (sem a API nem o ambiente-init), para rodar a API com dotnet run
(cd docker && docker compose up -d postgres redis kafka kafka-init minio minio-init rabbitmq mailpit apicurio keycloak clamd-verificador verificador)

# Stack COMPLETA (infra + 3 APIs + gateway Traefik + 4 frontends conteinerizados).
# Copie os dois templates e suba — nada a editar. As APIs validam o realm `unifesspa`
# (o mesmo dos clients *-web); frontends em 4200-4203, gateway em :5000. Pré-requisito:
# uniplus-web clonado lado a lado (build context ../../uniplus-web). Ver CONTRIBUTING.md
# §"Subir a stack completa".
cp docker/.env.example docker/.env
cp docker/docker-compose.override.example.yml docker/docker-compose.override.yml
docker compose -f docker/docker-compose.yml -f docker/docker-compose.override.yml up -d --build

# Smoke/Newman (token via password grant): realinha as APIs ao realm `unifesspa-dev-local`
# e sobe só infra + APIs (sem os frontends). Ver CONTRIBUTING.md §"Smoke / Newman".
docker compose -f docker/docker-compose.yml -f docker/docker-compose.override.yml -f docker/docker-compose.smoke.yml \
  up -d postgres redis kafka minio apicurio keycloak uniplus-api geo-api portal-api

# Migration EF Core — ver CONTRIBUTING.md §Entity Framework, docs/guia-banco-de-dados.md e a ADR-0170.
# Até a implantação em produção de 02/12/2026, há apenas a migration `Inicial` do `MonolitoDbContext`.
# Se o modelo mudar ou ao rebasear nesse período, apague a `Inicial` e o snapshot e gere de novo.
# Depois da implantação, mantenha a `Inicial` e crie uma migration nova para cada mudança, preservando os dados.
# Ao rebasear depois da implantação, gere de novo apenas a migration própria ainda não integrada à main.
# O comando abaixo gera a `Inicial` antes da implantação; depois, use um nome para a migration nova.
# --startup-project src/host/...Host é OBRIGATÓRIO: os .Infrastructure dos módulos internos são class libraries
# puras, sem Program.cs/runtimeconfig; o Host é o único executável com o setup design-time do EF.
# Sem ele: System.IO.FileNotFoundException (System.Runtime 10.0.0.0). Geo e Portal são exceção
# (deployables autônomos com Program.cs próprio).
dotnet ef migrations add Inicial \
  --project src/host/Unifesspa.UniPlus.Monolito.Persistencia \
  --startup-project src/host/Unifesspa.UniPlus.Host \
  --context MonolitoDbContext --output-dir Migrations

# Confere, sem banco, que a migration cobre o modelo (roda no CI):
dotnet ef migrations has-pending-model-changes \
  --project src/host/Unifesspa.UniPlus.Monolito.Persistencia \
  --startup-project src/host/Unifesspa.UniPlus.Host --context MonolitoDbContext
```

O que o EF não representa (extensões, funções, gatilhos, exclusion constraints, índices de expressão, sementes por SQL) vive em scripts `.sql` idempotentes dentro de cada módulo: `Persistence/Scripts/Pre/*.sql` rodam antes da migration e `Persistence/Scripts/*.sql` depois, embutidos no assembly. Os objetos compartilhados (`btree_gist`, `plataforma.normalizar_para_comparacao`) ficam uma vez só no `Infrastructure.Core`, e rodam primeiro. Script de um módulo não referencia o esquema de outro. Sementes por código ficam na etapa posterior do módulo (`ExecutarEtapaPosteriorDaMigrationAsync`).

**Gerar novamente a `Inicial` até a implantação em produção de 02/12/2026** (mudou o modelo): `dotnet ef migrations remove` **conecta ao banco** (a fábrica de design-time usa uma connection string sintética — falha offline). Faça manual: apague o `<ts>_Inicial.cs`, o `.Designer.cs` e o `MonolitoDbContextModelSnapshot.cs`, **recompile** (o `--no-build` lê o assembly antigo e ainda "vê" a migration apagada), e rode `migrations add Inicial` de novo. Depois de gerar, recompile antes do `has-pending-model-changes`: com `--no-build` ele compara contra o assembly sem a migration nova. Depois da implantação, mantenha a `Inicial` e crie uma migration nova que preserve os dados existentes (ADR-0170, emendas 2 e 3). SQL não-trivial (CHECK com jsonpath, expressão Postgres) vai num script do módulo e se **valida contra um Postgres real antes** (`docker run postgres:18-alpine` + `psql -c`) — ex.: o `like_regex` do jsonpath do Postgres não aceita `\p{Z}`.

## Workflow obrigatório

### Regra de ouro: sem issue, sem código

- **NUNCA implementar código sem uma issue/story vinculada no GitHub** — toda implementação deve estar rastreada
- **NUNCA trabalhar diretamente na `main`** — sempre criar feature branch a partir de uma issue
- **NUNCA criar diretório local avulso** — sempre clonar o repositório remoto primeiro
- Antes de iniciar qualquer implementação, verificar:
  1. Existe uma issue aberta no GitHub para o trabalho?
  2. A issue tem critérios de aceite claros?
  3. Se não existe, **criar a issue primeiro** e só depois implementar
- Ao criar a branch, vincular à issue: `feature/{issue-number}-{slug}` ou `fix/{issue-number}-{slug}`

### Fluxo de trabalho

```
1. Issue no GitHub (story, task ou bug)
2. Clonar o repositório (ou pull se já clonado)
3. Criar feature branch: git checkout -b feature/{issue-number}-{slug}
4. Implementar na branch
5. Commit(s) com conventional commits
6. Push + criar PR vinculando a issue (Closes #N)
7. Review + merge
```

### Repositórios da organização

- Organização GitHub: `unifesspa-edu-br`
- `uniplus-api` — Backend .NET 10
- `uniplus-web` — Frontend Angular 20
- `uniplus-docs` — Documentação

## Git conventions

- **Branch naming:** `feature/{issue-number}-{slug}`, `fix/{issue-number}-{slug}`, `chore/{slug}`, `docs/{slug}`
- **Commits:** conventional commits em pt-BR — `feat(selecao): adicionar endpoint de criação de edital`
- **NUNCA commitar direto na main** — sempre feature branch + PR
- **NUNCA adicionar Co-Authored-By**
- **NUNCA usar --no-verify**

## Referências têm de se explicar sozinhas

Vale para **comentário de código, descrição de PR, corpo de issue e mensagem de commit** — tudo que sobrevive ao contexto em que foi escrito.

**Nunca usar rótulo interno solto.** Numeração de PR de um plano de trabalho, letra de achado de revisão, sigla de decisão, número de rodada — só existem dentro do documento que os definiu. Para quem lê o código ou o PR seis meses depois, são ruído que obriga a caçar o significado num arquivo que talvez nem esteja no repositório.

A referência tem de carregar o **conteúdo**, não o ponteiro:

| Não | Sim |
|---|---|
| `// gate conforme A5` | `// COR_RACA é categórico estático: os valores de domínio vivem em FatoValorDominio` |
| "aplica S3 e S10" | "MODALIDADE resolve por candidato e processo; a restrição por oferta de curso é passo da classificação" |
| "corrige o achado da rodada 10" | "trata o fato ausente como indeterminado em vez de falso" |
| "depende do PR 3" | "depende do PR que generaliza a gramática de binding do fato derivado" |

**Identificador rastreável é permitido quando a prosa já explica o assunto.** O token acrescenta rastreabilidade, não substitui o sentido. `ADR-0111`, `UNI-REQ-0078`, `Lei 12.711/2012`, `#927` e `arquivo:linha` são legítimos **desde que** a frase continue compreensível se o leitor ignorar o token:

- ✅ `// Pares de elegibilidade e opt-in do formulário de cotas (UNI-REQ-0078)`
- ✅ "a imutabilidade de código de fato fixada na ADR-0111"
- ❌ `// conforme UNI-REQ-0078` — sem a prosa, o token é a única informação

Vale também para **títulos de seção** em PR e issue: nomear pelo assunto, não pelo rótulo.

A regra é a mesma que proíbe citar ferramenta de IA ou processo de revisão em código-fonte: o artefato registra o **porquê técnico ou de negócio**, nunca o caminho burocrático que levou até ele.

## Idioma

- Documentação e strings user-facing em **português do Brasil**
- Termos técnicos em inglês mantidos sem tradução (API, CQRS, Wolverine, etc.)
- Nomes de código seguem a naturalidade: termos técnicos consagrados em inglês e conceitos do projeto em pt-BR, conforme [Idioma dos nomes](CONTRIBUTING.md#idioma-dos-nomes).
