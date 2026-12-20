# Guia Golden Path — Wolverine no `uniplus-api`

Guia operacional em pt-BR para criar novos commands, queries, handlers e domain events no `uniplus-api` usando **Wolverine + EF Core 10 + PostgreSQL 18**. Cada repositório de código mantém seu próprio guia adaptado ao contexto técnico — backend (.NET 10 / C# 14 / Wolverine / Clean Architecture) tem convenções específicas que não fazem sentido no `uniplus-web` (Angular / Nx) nem no `uniplus-docs` (especificações).

**Papéis:**

- **Este guia** é a fonte do **"como fazer"** — setup canônico, exemplos copiáveis, FAQ operacional do dia a dia.
- **As ADRs canônicas** são a fonte do **"o quê e por quê"** — decisão, contratos, escopo, guardrails, alternativas:
  - [ADR-0003](adrs/0003-wolverine-como-backbone-cqrs.md) — Wolverine como backbone CQRS in-process.
  - [ADR-0004](adrs/0004-outbox-transacional-via-wolverine.md) — Outbox transacional via Wolverine + EF Core sobre PostgreSQL.
  - [ADR-0005](adrs/0005-cascading-messages-para-drenagem-de-domain-events.md) — Cascading messages como drenagem canônica de domain events.
  - [ADR-0040](adrs/0040-helper-wolverine-outbox-cascading-canonico.md) — Helper canônico `UseWolverineOutboxCascading` para configuração compartilhada por módulo.
  - [ADR-0041](adrs/0041-padrao-retorno-handlers-wolverine-cascading.md) — Padrão de retorno `(Result, IEnumerable<object>)` em handlers que mutam agregados.
  - [ADR-0044](adrs/0044-roteamento-domain-events-pg-queue-kafka-opcional.md) — Roteamento produtivo de domain events.

Dúvidas sobre implementação no dia a dia ficam neste guia. Dúvidas sobre contrato, escopo ou reversibilidade vão para a ADR correspondente. Mudanças de escopo (novas abstrações, adoção de features avançadas do Wolverine) exigem emenda à ADR-0003 com PR explícito.

> **Exemplos e métricas de qualidade:** os exemplos deste guia mostram o encaixe no Wolverine (assinatura, retorno, cascading), não o tamanho. Alguns deles, como o handler do Passo 2 (longo e com 8 parâmetros) e a query que vem logo depois, passam dos limites e são dívida, não modelo. Código novo segue os limites do `CONTRIBUTING.md`, seção "Métricas de qualidade": método até 15 linhas pela MA0051, até 7 parâmetros, sem supressão de aviso.

> **Princípio central:** habilitar o time antes de completar a arquitetura. Apenas duas abstrações (`ICommandBus`, `IQueryBus`) cruzam para `Application`. Drenagem de domain events não é abstração — é convenção de retorno do handler (cascading messages, ADR-0005). Features avançadas do Wolverine (sagas, scheduled messages, middleware custom específico) ficam fora do escopo até um caso de uso concreto pedir.

## Arquitetura resumida

```text
┌────────────────────────────────────────────────────────────┐
│  Application.Abstractions/Messaging/                       │
│    ICommandBus    Send<TResponse>(ICommand<TResponse>)     │
│    IQueryBus      Send<TResponse>(IQuery<TResponse>)       │
│    ICommand<T>    (marker)                                 │
│    IQuery<T>      (marker)                                 │
└──────────────────▲─────────────────────────────────────────┘
                   │ apenas estes 2 contratos vazam para Application
┌──────────────────┴─────────────────────────────────────────┐
│  Infrastructure.Core/Messaging/                            │
│    WolverineCommandBus      → IMessageBus.InvokeAsync      │
│    WolverineQueryBus        → IMessageBus.InvokeAsync      │
│    UseWolverineOutboxCascading (helper canônico, ADR-0040) │
│    UseFluentValidation             (FluentValidation)      │
│    WolverineLoggingMiddleware      (LoggerMessage)         │
│                                                            │
│  Wolverine cuida de:                                       │
│   • Discovery de handlers por convenção (assembly scan)    │
│   • Outbox transacional EF Core + PostgreSQL (ADR-0004)    │
│   • Cascading messages com atomicidade write+evento        │
│   • Middleware Command/Query                               │
└────────────────────────────────────────────────────────────┘
```

Handlers e código de domínio **nunca** importam `Wolverine.*`. Usam apenas os contratos do projeto. Isso é enforçado via fitness test ArchUnitNET ([ADR-0012](adrs/0012-archunitnet-como-fitness-tests-arquiteturais.md)).

## Configuração canônica

A configuração Wolverine vive no helper `UseWolverineOutboxCascading` em `src/shared/Unifesspa.UniPlus.Infrastructure.Core/Messaging/WolverineOutboxConfiguration.cs` ([ADR-0040](adrs/0040-helper-wolverine-outbox-cascading-canonico.md)). Cada `*.API/Program.cs` consome o helper passando connection string name + um callback opcional de roteamento específico do módulo:

```csharp
// src/host/Unifesspa.UniPlus.Host/Program.cs (composition root do monólito)
Action<WolverineOptions> configurarSelecaoRouting =
    builder.Services.AddSelecaoMessaging(builder.Configuration, builder.Environment);

builder.Host.UseWolverineOutboxCascading(
    builder.Configuration,
    connectionStringName: "UniPlusDb",
    configureRouting: opts =>
    {
        // Wolverine escaneia o entry assembly por padrão; handlers
        // produtivos vivem em Selecao.Application/Infrastructure — incluir
        // explicitamente para que PublicarProcessoSeletivoCommandHandler
        // (e futuros) sejam descobertos. Obrigatório por ADR-0043.
        opts.Discovery.IncludeAssembly(typeof(CriarProcessoSeletivoCommand).Assembly);
        opts.Discovery.IncludeAssembly(typeof(ProcessoPublicadoToKafkaCascadeHandler).Assembly);

        // Roteamento específico do módulo Selecao (ADR-0044) — PG queue
        // domain-events sempre; Kafka processo_seletivo_events quando
        // configurado. O módulo é dono do próprio wiring
        // (SelecaoMessagingRegistration); o host só compõe.
        configurarSelecaoRouting(opts);
    });
```

> **`IncludeAssembly` é obrigatório** ([ADR-0043](adrs/0043-discovery-explicito-application-via-includeassembly.md)). Sem essa linha, Wolverine só escaneia o entry assembly (`*.API`) e não encontra os handlers em `*.Application` — `_commandBus.Send(...)` falha em runtime com `No handler found for ...`.

O helper centraliza as invariantes compartilhadas:

- `UseEntityFrameworkCoreTransactions` — atomicidade write+evento.
- `PersistMessagesWithPostgresql(..., schemaName: "wolverine")` — outbox no schema dedicado.
- `Policies.AutoApplyTransactions()` — handlers que tocam DbContext entram em transação automática.
- `Policies.UseDurableOutboxOnAllSendingEndpoints()` — durabilidade Kafka quando broker indisponível.
- `UseFluentValidation` (middleware FluentValidation do Wolverine) + `WolverineLoggingMiddleware` — pipeline de validação + logging estruturado.
- **Auto-build do schema Wolverine desligado** — o helper **não** chama `AutoBuildMessageStorageOnStartup()`. Em produção, o operador roda `dotnet wolverine db-apply` (CLI da JasperFx) como step do pipeline de deploy, similar a `dotnet ef database update` ([ADR-0039](adrs/0039-provisioning-schema-wolverine-via-deploy.md)). Em testes integrados, a `CascadingFixture` usa `EnsureCreatedAsync` no Postgres efêmero do testcontainer.

Connection string e Kafka bootstrap são lidos lazy dentro do callback de `UseWolverine`, no startup do host — momento em que os providers de configuração já materializaram (env vars, appsettings). Esse padrão é compatível com o test fixture que injeta override via env var ([ADR-0038](adrs/0038-override-configuracao-em-testes-via-env-vars.md)).

> **Invariante crítico do projeto:** `PublishDomainEventsFromEntityFrameworkCore` está **desabilitado** por configuração — não há scraper EF varrendo `EntityBase.DomainEvents` ao final da transação. Eventos só são entregues ao bus quando o handler os retorna explicitamente via cascading ([ADR-0005](adrs/0005-cascading-messages-para-drenagem-de-domain-events.md)). Um handler que muta entidade e retorna apenas `Result` deixa os eventos acumulados sem nunca despachá-los — bug silencioso. Não há fitness test guardando essa invariante hoje (issue conhecida); revisão de código + a categoria `OutboxCascading` cobrem em parte. Reintroduzir o scraper exige PR explícito que reverta o helper `UseWolverineOutboxCascading` — não acontece por acidente.

## Service location e codegen (ADR-0098)

O Wolverine gera o adaptador de cada chain em tempo de compilação, **inlinando** a
construção das dependências do handler. Quando uma dependência tem registro que o
codegen não enxerga — uma _opaque lambda factory_ ou um tipo concreto **não-público** —
ele cai em **service location** (resolve via `IServiceProvider` no invoke).

A política é travada em **`ServiceLocationPolicy.NotAllowed`** no helper
`UseWolverineOutboxCascading` ([ADR-0098](adrs/0098-politica-de-service-location-do-codegen-wolverine.md)),
antecipando o default do Wolverine 6.0: uma dependência opaca numa chain de handler
**falha a geração** (`InvalidServiceLocationException`) em vez de degradar em silêncio.

Regra prática ao escrever infraestrutura consumida por handlers:

- **Tipos concretos (repos, readers, services) devem ser `public sealed`.** Um tipo
  `internal` injetado num handler dispara service location. Tornar `public` é o **root
  fix preferido** — o codegen passa a construí-lo inline.
- **Prefira `AddScoped<TInterface, TImpl>()` concreto** a `AddScoped<TInterface>(sp => ...)`.
  A lambda é opaca ao codegen.
- **Quando o forwarding/opacidade é obrigatório, declare opt-in explícito.** Dois casos
  legítimos no projeto:
  - **Unit of Work** — `AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<MonolitoDbContext>())`
    encaminha para a MESMA instância do contexto único (atomicidade write+evento, ADR-0004).
    `AddScoped<IUnitOfWork, MonolitoDbContext>()` criaria uma 2ª instância → proibido. O `IUnitOfWork`
    é único para os módulos internos (ADR-0170) e tem uma só opção de codegen.
  - **`Lazy<T>`** (ex.: `Lazy<ICacheService>` do `CepResolver`, que difere o connect do
    Redis) — não há forma `AddScoped<Lazy<T>, TImpl>()`.

  A autorização de `IUnitOfWork` fica em `MonolitoCodegenRegistration`. Outros tipos são
  autorizados no registro adequado do monólito ou do módulo (`*CodegenRegistration`); o
  host compõe os registros:

  ```csharp
  // src/host/Unifesspa.UniPlus.Monolito.Persistencia/MonolitoCodegenRegistration.cs
  public static void ConfigurarCodegenWolverine(WolverineOptions opts)
  {
      ArgumentNullException.ThrowIfNull(opts);
      opts.CodeGeneration.AlwaysUseServiceLocationFor<IUnitOfWork>();
  }
  ```

  ```csharp
  // host: dentro do configureRouting de UseWolverineOutboxCascading
  MonolitoCodegenRegistration.ConfigurarCodegenWolverine(opts);
  SelecaoCodegenRegistration.ConfigurarCodegenWolverine(opts);
  ConfiguracaoCodegenRegistration.ConfigurarCodegenWolverine(opts);
  ```

  O helper compartilhado `WolverineOutboxConfiguration` permanece **agnóstico** dos tipos
  de cada módulo (Clean Arch — `Infrastructure.Core` não referencia a Application dos
  módulos). A unidade de trabalho tem uma só autorização no registro do monólito.

> **Guarda automática.** `ServiceLocationGuardTests` (host monólito) sobe o
> host sob `NotAllowed` e gera todas as chains, inclusive as de eventos, falhando e **nomeando o
> tipo ofensor** se alguma exigir service location sem opt-in. Na montagem, o comando
> `conferir-service-location` aplica a mesma verificação. O job Build também roda
> esse comando para o Host e o Portal. Adicionou uma dependência
> opaca num handler e o teste quebrou? Corrija na raiz (torne o concreto público) ou,
> se a opacidade for obrigatória, declare a autorização no registro adequado: a de
> `IUnitOfWork` fica em `MonolitoCodegenRegistration`; as de outros tipos ficam no registro adequado
> do monólito ou do módulo (`*CodegenRegistration`).
> O Geo teve sua própria guarda equivalente antes de ser extraído para repositório
> dedicado ([ADR-0099](adrs/0099-geo-como-repositorio-dedicado.md)); hoje ela vive lá.

## Fitness test ArchUnitNET

A biblioteca canônica de fitness tests arquiteturais é **ArchUnitNET** ([ADR-0012](adrs/0012-archunitnet-como-fitness-tests-arquiteturais.md)). O encapsulamento `Application` ↛ `Wolverine` é garantido por testes que falham o build no CI:

```csharp
// tests/Unifesspa.UniPlus.Selecao.ArchTests/Stage1ArchitectureRulesTests.cs
[Fact]
public void ApplicationEDomain_NaoDependemDeWolverine()
{
    Classes()
        .That()
        .ResideInAssembly(typeof(SelecaoApplicationMarker).Assembly)
        .Or()
        .ResideInAssembly(typeof(SelecaoDomainMarker).Assembly)
        .Should()
        .NotDependOnAny(
            Types()
                .That()
                .ResideInNamespace("Wolverine", useRegularExpressions: false))
        .Check(Architecture);
}
```

A regra de Seleção confere o encapsulamento do Wolverine; as referências declaradas pelos projetos de Ingresso garantem a ausência dessa dependência.

## Passo 1 — definir o command (ou query)

**Commands** representam intenções de mudança de estado. **Queries** representam leitura. Ambos são `sealed record`s, mas com convenções de retorno distintas:

```csharp
// src/selecao/Unifesspa.UniPlus.Selecao.Application/Commands/ProcessosSeletivos/PublicarProcessoSeletivoCommand.cs
namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

public sealed record PublicarProcessoSeletivoCommand(
    Guid ProcessoSeletivoId,
    string? Numero,
    DateOnly PeriodoInscricaoInicio,
    DateOnly PeriodoInscricaoFim,
    Guid DocumentoEditalId) : ICommand<Result>;
```

```csharp
// src/selecao/Unifesspa.UniPlus.Selecao.Application/Queries/ProcessosSeletivos/ObterProcessoSeletivoQuery.cs
namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;

// Queries retornam o DTO direto (`?` quando "não encontrado" é caso normal).
public sealed record ObterProcessoSeletivoQuery(Guid Id) : IQuery<ProcessoSeletivoDto?>;
```

```csharp
// src/selecao/Unifesspa.UniPlus.Selecao.Application/Queries/ProcessosSeletivos/ListarProcessosSeletivosQuery.cs
public sealed record ListarProcessosSeletivosQuery(Guid? AfterId, int Limit, PaginationDirection Direction)
    : IQuery<ListarProcessosSeletivosResult>;
```

**Convenções:**

- `sealed record` — valor, igualdade estrutural, imutável.
- Namespace: `<Module>.Application.{Commands,Queries}.<Feature>`.
- Nome termina em `Command` (mutação) ou `Query` (leitura).
- **Commands** retornam `Result` ou `Result<T>` — nunca `void`, nunca `Task`, nunca o tipo de domínio direto. Mantém o contrato de erro explícito ([ADR-0046](adrs/0046-validacao-de-regras-sem-excecao-result-failure.md)).
- **Queries** retornam o **DTO de leitura direto** (`ProcessoSeletivoDto?`, `ListarProcessosSeletivosResult`) — sem `Result<T>`. Queries não falham por regra de negócio; falham por entrada inválida (`ValidationException` via middleware) ou erro técnico (mapeado pelo `GlobalExceptionMiddleware`). Essa simetria evita boilerplate de `Result.Failure` em caminhos de leitura onde "não encontrado" é resposta normal (`null` ou coleção vazia).

## Passo 2 — escrever o command handler que muta agregado

Handlers são classes `sealed class` ou `static class` convention-based. **Sem interface. Sem atributo. Sem registro no DI.** Wolverine descobre pelo nome (`<Command>Handler`) e pelo método (`Handle`).

Quando o handler **muta agregado** e o agregado emite domain events, o retorno é uma **tupla** `(Result, IEnumerable<object>)` ([ADR-0041](adrs/0041-padrao-retorno-handlers-wolverine-cascading.md)). O Wolverine reconhece o padrão, propaga a `Result` para o caller via `ICommandBus.Send<Result>` e captura o `IEnumerable<object>` como cascading messages, persistindo cada envelope no outbox dentro da `IEnvelopeTransaction` ativa — atomicidade write+evento garantida por design.

Slice de referência (Story #759, T4 #785): `src/selecao/Unifesspa.UniPlus.Selecao.Application/Commands/ProcessosSeletivos/PublicarProcessoSeletivoCommandHandler.cs`. O exemplo abaixo mostra a forma do handler e do retorno; o tamanho dele passa do limite de método (ver o aviso no início do guia), e o código novo divide carga, regra e persistência por responsabilidade.

```csharp
public static class PublicarProcessoSeletivoCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarProcessoSeletivoCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        ISnapshotPublicacaoCanonicalizer canonicalizer,
        IUnitOfWork unitOfWork,
        IUserContext userContext,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        // ... demais guards ...

        ProcessoSeletivo? processo = await processoSeletivoRepository
            .ObterComConfiguracaoAsync(command.ProcessoSeletivoId, cancellationToken)
            .ConfigureAwait(false);

        if (processo is null)
        {
            return (
                Result.Failure(new DomainError(
                    "ProcessoSeletivo.NaoEncontrado",
                    $"Processo Seletivo {command.ProcessoSeletivoId} não encontrado.")),
                []);
        }

        // ... carrega o documento confirmado, monta DadosEdital, canonicaliza
        // a configuração (ADR-0100) ...

        Result<PublicacaoResultado> publicarResult = processo.Publicar(
            dados, canonico.Bytes, canonico.SchemaVersion, canonico.AlgoritmoHash,
            documento.HashSha256!, atorUsuarioContaId, timeProvider);
        if (publicarResult.IsFailure)
        {
            return (Result.Failure(publicarResult.Error!), []);
        }

        await processoSeletivoRepository
            .AdicionarSnapshotPublicacaoAsync(publicarResult.Value!.Snapshot, cancellationToken)
            .ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        // ADR-0005 + ADR-0041: drenagem por cascading messages, DEPOIS do
        // SaveChanges bem-sucedido. Cast<object> garante o switch case
        // `IEnumerable<object>` em MessageContext.EnqueueCascadingAsync sem
        // depender de covariância implícita de IDomainEvent para object.
        return (Result.Success(), processo.DequeueDomainEvents().Cast<object>());
    }
}
```

**Pontos críticos:**

1. **Dependências vêm pelos parâmetros do método**, não pelo construtor. `IRepository<T>`, `IUnitOfWork`, `ILogger<T>`, services DI quaisquer — todos no método `Handle`. Convenção do Wolverine.
2. **Sem `IRequestHandler<,>` de MediatR.** A proibição consta da ADR-0003 e é conferida na revisão.
3. **`Handle` é `static` por padrão.** Reduz pressão de GC e elimina necessidade de instanciar a classe a cada request.
4. **Retorne `Result` ou `Result<T>`.** `throw` é apenas para erros técnicos inesperados ([ADR-0046](adrs/0046-validacao-de-regras-sem-excecao-result-failure.md)).
5. **Transaction é automática.** `Policies.AutoApplyTransactions()` envolve todo handler que toque `DbContext`.
6. **Domain events são retornados explicitamente.** `entity.DequeueDomainEvents().Cast<object>()` é o helper canônico do `EntityBase` — combina snapshot atômico e clear da coleção interna ([ADR-0005](adrs/0005-cascading-messages-para-drenagem-de-domain-events.md)).
7. **`DequeueDomainEvents()` deve vir DEPOIS de `SaveChangesAsync`.** Drenar antes do save abre janela em que o agregado fica sem eventos se houver rollback.

Handlers de **query** (leitura pura) seguem assinatura `Task<TResponse>` simples sem tupla, retornando o DTO direto. Slice de referência: `src/selecao/Unifesspa.UniPlus.Selecao.Application/Queries/ProcessosSeletivos/ObterProcessoSeletivoQueryHandler.cs`.

```csharp
public static class ObterProcessoSeletivoQueryHandler
{
    public static async Task<ProcessoSeletivoDto?> Handle(
        ObterProcessoSeletivoQuery query,
        IProcessoSeletivoRepository processoSeletivoRepository,
        CancellationToken ct)
    {
        ProcessoSeletivo? processo = await processoSeletivoRepository
            .ObterPorIdAsync(query.Id, ct)
            .ConfigureAwait(false);

        if (processo is null)
            return null;

        return new ProcessoSeletivoDto(
            processo.Id,
            processo.Nome,
            // ... demais campos do DTO
        );
    }
}
```

`null` aqui não é erro — é resposta semanticamente válida para "processo não encontrado". O controller mapeia `null` para `404 NotFound` no caminho HTTP, sem precisar instanciar `Result.Failure`. Query handlers podem ser declarados como `static class` (sem instanciamento por request) quando o método `Handle` é `static`.

## Passo 3 — escrever o domain event handler

Domain events reagem a fatos consumados. Mesmo padrão dos command handlers: classe pública (`sealed partial` quando usa `[LoggerMessage]` source generator) + método `static Handle`:

```csharp
// src/selecao/Unifesspa.UniPlus.Selecao.Application/Events/ProcessosSeletivos/ProcessoPublicadoEventHandler.cs
public sealed partial class ProcessoPublicadoEventHandler
{
    public static void Handle(
        ProcessoPublicadoEvent @event,
        ILogger<ProcessoPublicadoEventHandler> logger)
    {
        ArgumentNullException.ThrowIfNull(@event);
        ArgumentNullException.ThrowIfNull(logger);

        LogProcessoPublicadoRecebido(logger, @event.ProcessoSeletivoId, @event.EditalId);
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "ProcessoPublicadoEvent recebido. ProcessoSeletivoId={ProcessoSeletivoId} EditalId={EditalId}")]
    private static partial void LogProcessoPublicadoRecebido(
        ILogger logger,
        Guid processoSeletivoId,
        Guid editalId);
}
```

**Regras:**

- Retorne `Task` ou `void` (não `Task<TResponse>`). Event handlers não decidem sobre resposta HTTP — são side-effects reativos.
- **Logging via `[LoggerMessage]` source generator é obrigatório** — chamadas diretas a `_logger.LogInformation(...)` etc. são bloqueadas pelo analisador `CA1848` com `TreatWarningsAsErrors`.
- **Não engula falhas transitórias.** Wolverine entrega eventos at-least-once: se o handler completar normalmente, a mensagem é considerada processada. Para falhas retryables (rede instável, serviço externo indisponível, deadlock transient), **deixe a exceção propagar** — Wolverine aplica a política de retry configurada e, esgotada, manda para dead letter. Apenas suprima erros que sejam **esperados e idempotentes** ("já processado", "estado consistente"). Handlers devem ser idempotentes por convenção (mesma mensagem entregue duas vezes não deve duplicar side-effect).
- Um evento pode ter múltiplos handlers. Wolverine invoca todos.
- **Não suprima aviso do analisador** ([ADR-0160](adrs/0160-supressao-de-aviso-do-analisador-proibida.md)). O sufixo `EventHandler` dispara hoje o `CA1711`, e o arquivo real do exemplo ainda o cala com `[SuppressMessage]`: isso é dívida, não padrão a copiar. A correção estrutural dos avisos dos handlers (`CA1711`, `CA1515`, `CA1812`) está na issue #2345.

## Invocando bus a partir de um controller

Controllers MVC ([ADR-0036](adrs/0036-controllers-mvc-para-negocio-minimal-api-para-shared.md)) injetam `ICommandBus` ou `IQueryBus` + `IDomainErrorMapper` e seguem o padrão canônico **success-then-failure** ([ADR-0024](adrs/0024-mapeamento-domain-error-http.md)):

```csharp
[ApiController]
[Route("api/selecao/processos-seletivos")]
[Authorize(Roles = "plataforma-admin")]
public sealed class ProcessoSeletivoController(
    ICommandBus commandBus,
    IQueryBus queryBus,
    IDomainErrorMapper mapper) : ControllerBase
{
    private readonly ICommandBus _commandBus = commandBus;
    private readonly IQueryBus _queryBus = queryBus;
    private readonly IDomainErrorMapper _mapper = mapper;

    [HttpPost("{id:guid}/publicacao")]
    [RequiresIdempotencyKey]
    public async Task<IActionResult> Publicar(
        Guid id, [FromBody] PublicarProcessoSeletivoRequest request, CancellationToken ct)
    {
        Result resultado = await _commandBus.Send(
            new PublicarProcessoSeletivoCommand(
                id, request.Numero, request.PeriodoInscricaoInicio, request.PeriodoInscricaoFim, request.DocumentoEditalId),
            ct);
        if (resultado.IsSuccess)
            return NoContent();
        return resultado.ToActionResult(_mapper);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> ObterPorId(Guid id, CancellationToken ct)
    {
        ProcessoSeletivoDto? processo = await _queryBus.Send(new ObterProcessoSeletivoQuery(id), ct);
        return processo is null ? NotFound() : Ok(processo);
    }
}
```

**Padrão canônico de mapping `Result` → HTTP:**

- Comando bem-sucedido → controller decide o status code apropriado (`NoContent`, `Created`, `Ok` com payload).
- Comando falho → `resultado.ToActionResult(_mapper)` mapeia `DomainError` para `ProblemDetails` RFC 9457 ([ADR-0023](adrs/0023-wire-formato-erro-rfc-9457.md), [ADR-0024](adrs/0024-mapeamento-domain-error-http.md)).
- **`ToActionResult` exige `IDomainErrorMapper` injetado e só é válido para failures** — chamar em `Result.Success` lança exceção. Por isso o pattern é sempre `if (IsSuccess) return ...; return resultado.ToActionResult(_mapper);`, nunca `return resultado.ToActionResult()` direto.

Slice canônico real: `src/selecao/Unifesspa.UniPlus.Selecao.API/Controllers/ProcessoSeletivoController.cs`.

**Nunca** injete `IMessageBus` do Wolverine diretamente em controllers ou handlers. Sempre `ICommandBus` ou `IQueryBus` — contrato enforçado pela ArchUnitNET.

## Validações via FluentValidation middleware

Validação de comando/query usa o middleware FluentValidation do Wolverine (`UseFluentValidation`) automaticamente — basta declarar um validator em `Application` no mesmo namespace do command:

```csharp
public sealed class PublicarProcessoSeletivoCommandValidator : AbstractValidator<PublicarProcessoSeletivoCommand>
{
    public PublicarProcessoSeletivoCommandValidator()
    {
        RuleFor(x => x.ProcessoSeletivoId).NotEmpty();
        RuleFor(x => x.DocumentoEditalId).NotEmpty();
        RuleFor(x => x.PeriodoInscricaoFim).GreaterThanOrEqualTo(x => x.PeriodoInscricaoInicio);
    }
}
```

O middleware Wolverine intercepta antes do handler. Quando `ValidationResult` tem failures, **lança `FluentValidation.ValidationException`** — o handler nunca é invocado. A exceção é capturada pelo `GlobalExceptionMiddleware`, que produz `application/problem+json` com `422 Unprocessable Entity` (RFC 9457).

**Importante:** validação **não** retorna `Result.Failure(...)` do bus. O caminho de exception → 422 é o boundary canônico de validação no projeto ([ADR-0024](adrs/0024-mapeamento-domain-error-http.md)). `Result.Failure` continua sendo o caminho de **regra de negócio** (estado do agregado, invariantes de domínio), não de **forma** dos dados de entrada.

**Handlers não chamam validator manualmente.**

## O que NÃO fazer

Lista prescritiva. Cada item é uma violação que CI ou review vai sinalizar:

- ❌ **Não** importar `Wolverine.*` em código de `Application`, `Domain` ou módulos. Use apenas `ICommandBus`/`IQueryBus`. Fitness test ArchUnitNET bloqueia.
- ❌ **Não** declarar `IRequestHandler<,>` de MediatR. A proibição consta da ADR-0003 e é conferida na revisão.
- ❌ **Não** registrar handlers manualmente no DI (`services.AddTransient<...>`). Wolverine descobre via assembly scan ([ADR-0043](adrs/0043-discovery-explicito-application-via-includeassembly.md)).
- ❌ **Não** adicionar `[Handler]`, `[Command]` ou markers semelhantes. A convenção (classe pública + método `Handle`) basta.
- ❌ **Não** introduzir `ISaga`, `IScheduler`, `IOutbox` como contratos de aplicação. Se precisar da capacidade, abra PR propondo emenda à ADR-0003.
- ❌ **Não** lance `ValidationException` dentro de handlers. Retorne `Result.Failure(...)`.
- ❌ **Não** acesse a tabela de outbox (`wolverine.wolverine_outgoing_envelopes`) diretamente. É detalhe de infraestrutura.
- ❌ **Não** chame `IMessageBus.Publish` direto após `SaveChangesAsync` para drenar eventos. Use `entity.DequeueDomainEvents().Cast<object>()` no return da tupla — caminho via cascading respeita a `IEnvelopeTransaction` ativa.
- ❌ **Não** use `_logger.LogInformation(...)` direto. Padrão obrigatório `[LoggerMessage]` source generator (CA1848).
- ❌ **Não** habilite `EnableRetryOnFailure` em DbContext usado por handlers Wolverine — incompatível com `Policies.AutoApplyTransactions` ([ADR-0004](adrs/0004-outbox-transacional-via-wolverine.md)).
- ❌ **Não** injete em handler tipo concreto `internal` nem dependência registrada por lambda opaca (`AddScoped<T>(sp => ...)`) sem opt-in. Sob `ServiceLocationPolicy.NotAllowed` ([ADR-0098](adrs/0098-politica-de-service-location-do-codegen-wolverine.md)) a geração de código falha. Torne o concreto `public` (root fix) ou, se a opacidade for obrigatória (encaminhamento da unidade de trabalho ou `Lazy<T>`), declare `AlwaysUseServiceLocationFor<T>()` no registro adequado: `IUnitOfWork` em `MonolitoCodegenRegistration` e os outros tipos no registro adequado do monólito ou do módulo. `ServiceLocationGuardTests` guarda.

## FAQ

### Por que `static` no método `Handle`?

Reduz pressão de GC (zero alocação para a instância do handler) e enfatiza que o método é função pura sobre os parâmetros injetados. Wolverine source generator gera código otimizado em tempo de compilação — `static` torna o caminho mais direto.

### Por que dependências via parâmetros do método, não pelo construtor?

Convenção do Wolverine. O framework gera código source-generated para cada handler, eliminando reflection em runtime. O parâmetro do método é o input para esse código gerado. Como efeito colateral, fica mais fácil testar: o método é essencialmente uma função — passe os argumentos, asserte o retorno.

### Onde o outbox aparece?

Em lugar nenhum visível para quem escreve handler. Fluxo:

1. Handler retorna tupla `(Result, IEnumerable<object>)`.
2. Wolverine `CaptureCascadingMessages` percorre o `IEnumerable<object>` e instala cada envelope no `wolverine.wolverine_outgoing_envelopes` dentro da `IEnvelopeTransaction` da política `AutoApplyTransactions` + `EnrollDbContextInTransaction`.
3. Após `SaveChangesAsync` cometer com sucesso, Wolverine despacha os eventos via PostgreSQL queue (intra-módulo) e/ou Kafka (inter-módulo, [ADR-0044](adrs/0044-roteamento-domain-events-pg-queue-kafka-opcional.md)).
4. Se a transação fizer rollback, os eventos não são despachados. Atomicidade garantida por design.

### Como testar um handler?

Dois cenários, alinhados a [ADR-0046](adrs/0046-validacao-de-regras-sem-excecao-result-failure.md). Evite `UseInMemoryDatabase` — o provider in-memory diverge materialmente do PostgreSQL ([ADR-0007](adrs/0007-postgresql-18-como-banco-primario.md)) e a própria Microsoft desaconselha.

**Handler unitário (lógica pura)** — chame o método `static` direto, passe test doubles (NSubstitute) e `Bogus` para fakes, asserte o `Result` e o `IEnumerable<object>` retornado. Não precisa de fixture com Postgres real:

```csharp
[Fact]
public async Task Deve_falhar_quando_processo_nao_encontrado()
{
    var repository = Substitute.For<IProcessoSeletivoRepository>();
    repository.ObterComConfiguracaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
        .Returns((ProcessoSeletivo?)null);
    // ... demais dependências via Substitute.For<T>() ...

    var (resposta, eventos) = await PublicarProcessoSeletivoCommandHandler.Handle(
        new PublicarProcessoSeletivoCommand(Guid.NewGuid(), null, DateOnly.MinValue, DateOnly.MaxValue, Guid.NewGuid()),
        repository,
        documentoAPublicarRepository,
        canonicalizer,
        unitOfWork,
        userContext,
        timeProvider,
        CancellationToken.None);

    resposta.IsFailure.Should().BeTrue();
    resposta.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    eventos.Should().BeEmpty();
}
```

**Handler de integração com Postgres** — `Testcontainers.PostgreSql` + fixture compartilhada `CascadingApiFactory` que herda da configuração produtiva via `Program.cs` real ([ADR-0045](adrs/0045-test-factory-remove-wolverine-runtime.md)). Validações cobrem `Category=OutboxCapability` e `Category=OutboxCascading` — conferir suíte em `tests/<Module>.IntegrationTests/`.

### Como adicionar um novo domain event?

1. Criar `sealed record` extendendo `DomainEventBase` em `<Module>.Domain/Events/`:

   ```csharp
   public sealed record InscricaoRealizadaEvent(
       Guid InscricaoId,
       Guid CandidatoId,
       Guid EditalId) : DomainEventBase;
   ```

2. Dentro da entidade, chamar `AddDomainEvent(new InscricaoRealizadaEvent(...))` na transição de estado que emite o evento.
3. Garantir que o command handler que mutou o agregado retorna `entity.DequeueDomainEvents().Cast<object>()` na segunda posição da tupla.
4. Opcionalmente, criar um `EventHandler` em `<Module>.Application/Events/<Feature>/` seguindo o Passo 3 acima.
5. Atualizar o `configureRouting` callback de `UseWolverineOutboxCascading` no `Program.cs` se o evento precisa cruzar módulo via Kafka ([ADR-0044](adrs/0044-roteamento-domain-events-pg-queue-kafka-opcional.md)).

### Por que o helper `UseWolverineOutboxCascading` em vez de configurar inline em cada `Program.cs`?

Centralização das invariantes compartilhadas elimina drift entre módulos ([ADR-0040](adrs/0040-helper-wolverine-outbox-cascading-canonico.md)). Se um dia alguém esquecer `Policies.UseDurableOutboxOnAllSendingEndpoints()` em um dos módulos, a inconsistência vira bug silencioso (um persiste, outro não). Helper único com 3 eixos de variação (connection string, Kafka key, routing callback) cobre todas as necessidades reais sem inflar com builder pattern.

### `PublishDomainEventsFromEntityFrameworkCore` é proibido?

É **desabilitado por configuração no projeto** — não há scraper EF varrendo `EntityBase.DomainEvents` ao final da transação. Eventos só são entregues quando o handler os retorna explicitamente. O caminho continua válido no framework como fallback excepcional para casos legados específicos (migração de código MediatR-style, agregados de bibliotecas externas), mas exigiria justificativa em ADR adicional.

### Existem handlers MediatR legados no projeto?

Não. O scaffolding inicial do projeto removeu MediatR antes do primeiro merge produtivo. A proibição está registrada na [ADR-0003](adrs/0003-wolverine-como-backbone-cqrs.md).

### Como funcionam as categorias de teste `OutboxCapability` e `OutboxCascading`?

- **`Category=OutboxCapability`** — cobre o outbox transacional ([ADR-0004](adrs/0004-outbox-transacional-via-wolverine.md)): persistência, atomicidade, recuperação, retry, dead letters, schema versioning. Aplicada também a fixtures HTTP/OpenAPI/listagem que herdam o pipeline produtivo — o filtro varre todos os contratos que dependem do outbox real.
- **`Category=OutboxCascading`** — cobre o caminho idiomático cascading ([ADR-0005](adrs/0005-cascading-messages-para-drenagem-de-domain-events.md)): drenagem via tupla de retorno, comportamento sob cancellation, atomicidade write+evento.
- Use os filtros sem hardcodar totais — `dotnet test --filter Category=OutboxCapability` lista os cenários atuais. A suíte combinada é o gate de regressão para qualquer mudança em handler que mute agregado ou em infraestrutura de outbox.

### E se eu precisar de saga / process manager para um fluxo cross-boundary?

Abrir PR propondo **emenda à ADR-0003** com:

- Descrição do caso de uso concreto (não hipotético).
- Proposta de onde a saga vive (qual módulo).
- Proposta de novas abstrações (se necessárias) em `Application.Abstractions`.
- Consequências e reversibilidade.

Apenas após emenda aceita, adicionar features avançadas do Wolverine.

## Referências

- [ADR-0003](adrs/0003-wolverine-como-backbone-cqrs.md) — Wolverine como backbone CQRS in-process.
- [ADR-0004](adrs/0004-outbox-transacional-via-wolverine.md) — Outbox transacional via Wolverine + EF Core sobre PostgreSQL.
- [ADR-0005](adrs/0005-cascading-messages-para-drenagem-de-domain-events.md) — Cascading messages como drenagem canônica de domain events.
- [ADR-0012](adrs/0012-archunitnet-como-fitness-tests-arquiteturais.md) — ArchUnitNET como fitness tests arquiteturais.
- [ADR-0036](adrs/0036-controllers-mvc-para-negocio-minimal-api-para-shared.md) — Controllers MVC para negócio, Minimal API para shared.
- [ADR-0040](adrs/0040-helper-wolverine-outbox-cascading-canonico.md) — Helper canônico `UseWolverineOutboxCascading`.
- [ADR-0041](adrs/0041-padrao-retorno-handlers-wolverine-cascading.md) — Padrão de retorno `(Result, IEnumerable<object>)`.
- [ADR-0044](adrs/0044-roteamento-domain-events-pg-queue-kafka-opcional.md) — Roteamento produtivo de domain events.
- [ADR-0046](adrs/0046-validacao-de-regras-sem-excecao-result-failure.md) — Validação sem exceção via `Result.Failure`.
- [Wolverine — documentação oficial](https://wolverinefx.net/)
- [Wolverine — Cascading Messages](https://wolverinefx.net/guide/handlers/cascading.html)
- [Wolverine — Durable Outbox](https://wolverinefx.net/guide/durability/)

---

> **Histórico:** uma versão anterior deste guia vivia em `unifesspa-edu-br/uniplus-docs/docs/guia-wolverine-golden-path.md`, escrita para um estágio anterior do backbone (abstração `IDomainEventDispatcher` + flush automático após `SaveChangesAsync`). Pela regra de cada repositório manter seus próprios artefatos docs/, este guia é o canônico — a versão antiga foi marcada como histórica/superseded. Issue da migração: [`uniplus-api#353`](https://github.com/unifesspa-edu-br/uniplus-api/issues/353).
