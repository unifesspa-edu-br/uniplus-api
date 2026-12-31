---
status: "accepted"
date: "2026-04-28"
decision-makers:
  - "Tech Lead (CTIC)"
consulted:
  - "Council multi-advisor 2026-04-24"
---

# ADR-0003: Wolverine como backbone CQRS in-process

## Contexto e enunciado do problema

O `uniplus-api` precisa de um backbone para despachar commands, executar handlers de domain events e (em ADR separada) suportar outbox transacional sobre `EntityFrameworkCore`. A escolha do framework é independente da decisão de adotar Clean Architecture com CQRS (ADR-0002).

Três fatos forçam a decisão:

1. **MediatR** migrou para licenciamento comercial em 02/07/2025 (Lucky Penny Software, dual-license RPL 1.5 + tiers comerciais por tamanho de equipe). Procurement de autarquia federal não absorve licenças comerciais por desenvolvedor.
2. **MassTransit v9** virou comercial em Q1/2026 (Massient, Inc.); v8 fica em Apache 2.0 mas com EOL anunciado para fim de 2026.
3. **Construir in-house** (dispatcher + outbox + retries + sagas) foi explicitamente rejeitado pela governança como "alto custo de manutenção e reinvenção da roda".

A equipe não tem experiência prévia com Wolverine, Brighter ou Rebus — a curva de aprendizado é simétrica entre os candidatos.

## Drivers da decisão

- Licenciamento permissivo (MIT/Apache 2.0/BSD) sem tier comercial.
- Suporte first-class a outbox transacional sobre EF Core (decisão técnica de outbox em ADR-0004).
- Cadência ativa de releases e bus factor saudável (horizonte de projeto: 3–5 anos).
- Substituibilidade — código de aplicação não pode importar tipos do framework diretamente.

## Opções consideradas

- Wolverine (MIT, JasperFx)
- Brighter (Apache 2.0, comunidade independente)
- Continuar em MediatR sob RPL 1.5
- Implementar dispatcher + outbox in-house

## Resultado da decisão

**Escolhida:** Wolverine (MIT, JasperFx) como backbone CQRS in-process, sobre `EntityFrameworkCore` 10 + PostgreSQL.

Apenas dois contratos vivem em `Application.Abstractions/Messaging/`:

```csharp
public interface ICommandBus
{
    Task<TResponse> Send<TResponse>(
        ICommand<TResponse> command,
        CancellationToken ct = default);
}

public interface IQueryBus
{
    Task<TResponse> Send<TResponse>(
        IQuery<TResponse> query,
        CancellationToken ct = default);
}
```

A separação semântica entre `ICommandBus` e `IQueryBus` impede, na própria assinatura, que um `ICommand<TResponse>` seja despachado pelo bus de leitura ou um `IQuery<TResponse>` pelo bus de escrita.

Implementações ficam em `Infrastructure.Core/Messaging/` e encapsulam o `IMessageBus` do Wolverine. Código de aplicação e domínio **não importam `Wolverine.*` diretamente**.

A drenagem de domain events não passa por dispatcher injetado: handlers que mutam agregado devolvem os eventos no próprio retorno (`IEnumerable<object>` direto ou em tupla com a resposta), e o Wolverine despacha via cascading messages — caminho idiomático definido em ADR-0005.

Capacidades avançadas (sagas, process managers, scheduled messages, event sourcing) ficam **deliberadamente fora** desta decisão e só entram no projeto quando um caso de uso concreto exigir, com emenda a esta ADR.

> **Emenda (2026-05-25):** a [ADR-0069](0069-event-sourcing-seletivo-marten-contextos-criticos.md) ativou a exceção de **event sourcing** para agregados críticos (Seleção e Ingresso), com Marten como store `ancillary` sobre o PostgreSQL existente. As demais capacidades permanecem fora até justificativa própria. As abstrações `ICommandBus`/`IQueryBus` continuam sendo a entrada da Application — handlers event-sourced ficam na Infrastructure para não acoplar a camada a `Wolverine.*`.
>
> **Emenda (2026-06-26):** a validação FluentValidation do pipeline CQRS passou a usar o pacote oficial `WolverineFx.FluentValidation` (`opts.UseFluentValidation(RegistrationBehavior.ExplicitRegistration)`), substituindo o `WolverineValidationMiddleware` custom que resolvia `IValidator<>` via `IServiceProvider` (service location). O middleware gerado pelo pacote injeta os validators tipados pelo codegen — eliminando o warning de service-location e sendo forward-compat com a `ServiceLocationPolicy.NotAllowed` que vira default no Wolverine 6.0. O contrato externo não muda: a mesma `FluentValidation.ValidationException` é lançada e mapeada como 422 pelo `GlobalExceptionMiddleware`, e os validators continuam descobertos pelos `AddValidatorsFromAssembly` de cada módulo (por isso `ExplicitRegistration`). Para preservar o masking de PII (LGPD), um `IFailureAction<>` próprio (`PiiSafeValidationFailureAction`) substitui o default do pacote — que interpolaria o `ToString()` do command (com CPF/CNPJ/nome) na mensagem da exceção logada; o nosso lança `new ValidationException(failures)`, mantendo a mensagem restrita às falhas de regra, como o middleware antigo fazia. `WolverineFx.FluentValidation` é parte do próprio Wolverine (JasperFx), não do ecossistema CritterStack — permitido pelos riscos desta ADR. O `WolverineLoggingMiddleware` permanece custom.
>
> **Emenda (2026-08-04):** a proibição de importar `Wolverine.*` em Application/Domain ganha uma exceção estreita para `Wolverine.Attributes` — o namespace onde vive `[NonTransactional]`. Handlers que injetam um reader cross-módulo cujo `DbContext` difere do `DbContext` da própria `UnitOfWork` do módulo (ex.: `IUnidadeReader`, de Organização Institucional, injetado em `CriarProcessoSeletivoCommandHandler` de Seleção, issue #849) fazem o detector de transação do Wolverine.EntityFrameworkCore (`AutoApplyTransactions`, ADR-0004) falhar no boot por ambiguidade — dois `DbContext` alcançáveis, um só lugar para enrolar. `[NonTransactional]` é o único mecanismo que o próprio Wolverine expõe para essa exceção; não existe alternativa fluente registrável a partir do composition root (conferido por reflection sobre `Wolverine.dll` 5.40.0 — nenhuma API de exclusão de transação por tipo de mensagem fora do atributo). `Wolverine.Attributes.NonTransactionalAttribute` deriva só de `System.Attribute` (confirmado por reflection: zero campos, zero acoplamento ao `IMessageBus`/dispatch) — é um marcador lido pelo codegen em tempo de build, não uma dependência de runtime do framework. A exceção cobre **só** o namespace `Wolverine.Attributes`; todo o resto de `Wolverine.*` (bus, runtime, EF Core middleware) continua proibido em Application/Domain pela mesma regra de sempre. `CriarOfertaCursoCommandHandler` (Configuração) já usa `[NonTransactional]` pelo mesmo motivo — Configuração não tem o fitness test R2 (`Unifesspa.UniPlus.Configuracao.ArchTests` não existe), então essa emenda também fecha a lacuna de cobertura entre os dois módulos, sem afrouxar o restante da regra.
>
> **Emenda (2026-11-14):** com o contexto de persistência único ([ADR-0170](0170-contexto-de-persistencia-unico-para-os-modulos-do-monolito.md)) não há mais ambiguidade de `DbContext` e a exceção de 2026-08-04 deixa de ter motivo: os handlers de comando que a usavam participam da transação do Wolverine. `[NonTransactional]` só permanece em consultas que registram o acesso de forma síncrona no Kafka, para não segurar a conexão aberta enquanto o broker confirma.
>
> **Emenda (2026-10-06):** o gatilho diário da sincronização de discentes usa mensagem agendada durável, que se reagenda a cada ciclo. A exceção e as condições de durabilidade estão na [ADR-0140](0140-gatilho-diario-duravel-de-sincronizacao.md).
>
> **Emenda (2026-11-22):** o teste de arquitetura que procurava referências a `MediatR.*` em todos os assemblies do produto foi retirado. O pacote não existe no repositório e a proibição está registrada nesta ADR; o teste carregava a solução inteira em cada execução do CI sem proteger regra de arquitetura que outra conferência não cubra.
>
> **Emenda (2026-11-29):** fora de Development, o código que o Wolverine gera para cada handler deixa de ser compilado no primeiro uso: é gerado na montagem da imagem e carregado em modo `Static`, conforme a [ADR-0180](0180-codigo-dos-handlers-gerado-na-montagem-da-imagem.md).
>
> **Emenda (2026-12-23):** `[NonTransactional]` passa a ser admitido também em dois comandos da Seleção, que consultam o vínculo ativo de graduação na API acadêmica e gravam o resultado: o da pessoa convocada, na habilitação, e o da unidade responsável pela fase, para os convocados da chamada publicada ainda sem resultado ([ADR-0198](0198-consulta-do-vinculo-ativo-de-graduacao-na-api-academica.md)). O motivo é não segurar uma conexão do banco enquanto a API acadêmica responde. Os dois cumprem estas condições:
>
> - nenhuma transação fica aberta durante a consulta externa;
> - a consulta externa termina antes da gravação e, se falhar, nada é gravado;
> - a gravação é uma única instrução SQL, com todas as pessoas do pedido, e não altera resultado já guardado.
>
> Fora das consultas, `[NonTransactional]` também já é usado na entrega de e-mail (`EntregaDeEmail`), que trata mensagem da fila e não é comando. Esta emenda registra essa exceção: cada etapa do envio precisa ficar gravada antes da seguinte, para que uma queda não cause o reenvio de um e-mail já aceito ([ADR-0192](0192-o-pedido-duravel-de-email-contem-so-referencia-e-finalidade.md)). As condições acima valem para os dois comandos, não para ela.
>
> Outro comando ou tratador de mensagem só usa `[NonTransactional]` com nova emenda a esta ADR, ainda que cumpra as condições. Um teste de arquitetura confere que, fora das consultas, só esses três o usam. A emenda de 2026-11-14 continua valendo para as consultas.
>
> **Emenda (2026-12-26):** `[NonTransactional]` também é admitido no tratador que recebe o pedido de geração do documento do resultado, para que a conversão em PDF e o envio dos arquivos não mantenham aberta uma transação do banco. Antes de cada envio, o sistema registra a remoção do arquivo para 24 horas após o prazo da geração; a limpeza depende de execução posterior. Cada tentativa usa chaves próprias. Para concluir, uma transação toma as travas necessárias, relê o documento e confere os dados: somente se ele ainda estiver em geração, dentro do prazo e com os dados esperados, registra todos os arquivos e cancela suas remoções; caso contrário, não publica arquivos parciais. Entregas simultâneas podem gerar arquivos excedentes e disputar o encerramento, inclusive por falha; apenas a primeira que encerrar o documento altera sua situação. Após o prazo, a consulta apresenta como falha uma geração ainda registrada como em andamento. Das condições da emenda de 2026-12-23, esta exceção cumpre a primeira, porque nenhuma transação fica aberta durante a chamada externa; as outras duas não se aplicam como escritas, porque a geração grava mais de uma vez, e valem no lugar delas as descritas acima. O teste de arquitetura passa a admitir também esse tratador.

## Consequências

### Positivas

- Time pode produzir novos commands e handlers seguindo um único exemplo funcional.
- Outbox transacional é capacidade nativa do framework (ver ADR-0004).
- Contrato mínimo de duas abstrações mantém código de aplicação portável para Brighter como escape-hatch.
- Padrão CQRS preservado (ADR-0002 intacto).

### Negativas

- Zero experiência prévia da equipe — curva de aprendizado paga em trabalho real.
- Dependência da cadência de manutenção da JasperFx Software.
- Ecossistema CritterStack (Marten, CritterWatch) não pode virar dependência implícita — apenas Wolverine standalone.

### Riscos

- **Bus factor da JasperFx.** Mitigado pelo encapsulamento via `ICommandBus`/`IQueryBus` (e drenagem cascading definida em ADR-0005) — migração para Brighter custa 2–6 semanas conforme uso de features avançadas. Brighter fica nomeado como escape-hatch.
- **Features avançadas vazando para handlers.** Mitigado pela regra arquitetural enforçada por ArchUnitNET (ver ADR-0012) que proíbe imports de `Wolverine.*` fora de `Infrastructure.Core`.
- **Drift do CritterWatch como dependência implícita.** Observabilidade fica em OpenTelemetry (ver ADR-0018); `CritterWatch` é proibido como dependência load-bearing.

## Confirmação

- Fitness test ArchUnitNET `Stage1ArchitectureRulesTests.ApplicationEDomain_NaoDependemDeWolverine` (presente nos projetos de arquitetura de Seleção e Portal) falha o build se `Application.Abstractions`, as camadas Application ou Domain desses módulos importarem `Wolverine.*` (ver ADR-0012) — com a exceção estreita de `Wolverine.Attributes` registrada na emenda de 2026-08-04.
- A proibição do MediatR no produto fica registrada nesta ADR, sem teste de arquitetura dedicado (emenda de 2026-11-22).
- Teste de arquitetura: fora das consultas, só os comandos previstos na emenda de 2026-12-23 e a entrega de e-mail usam `[NonTransactional]`. Teste de integração: durante a espera pela API acadêmica, a verificação pedida pela pessoa convocada não mantém transação aberta.

## Prós e contras das opções

### Wolverine

- Bom, porque colapsa CQRS, outbox e Kafka transport em um framework coerente.
- Ruim, porque o ecossistema CritterStack pode pressionar adoção implícita de outras peças.

### Brighter

- Bom, porque tem bus factor maior e zero risco de tier comercial.
- Ruim, porque sagas exigem projeto separado (Darker), aumentando o footprint mental.

### MediatR sob RPL 1.5

- Bom, porque time já familiarizado.
- Ruim, porque licenciamento RPL 1.5 carece de avaliação jurídica e qualquer tier pago futuro é inviável para procurement.

### Dispatcher in-house

- Bom, porque elimina dependência externa.
- Ruim, porque outbox + retries + idempotência + Kafka producer + estado de saga reinventa um framework mantido — incompatível com equipe pequena em horizonte longo.

## Mais informações

- ADR-0004 define o outbox transacional sobre Wolverine + EF Core.
- ADR-0005 define a estratégia de drenagem de domain events via cascading messages.
- ADR-0069 ativa a exceção de event sourcing seletivo (Marten como store `ancillary`) prevista por esta ADR.
- ADR-0012 define ArchUnitNET como ferramenta de enforcement.
- ADR-0018 define OpenTelemetry como observabilidade obrigatória.
- [Wolverine documentation](https://wolverinefx.net/)
- [Brighter (escape-hatch nomeado)](https://github.com/BrighterCommand/Brighter)
- **Origem:** revisão das ADRs internas Uni+ ADR-002 (parte CQRS) e ADR-022 (não publicadas).

## Emenda (2026-11-22) — conferência das dependências

Em Ingresso, as referências dos projetos garantem a ausência de dependência de Wolverine; não há projeto de testes de arquitetura específico para o módulo.

## Emenda (2026-12-24) — atributo de consulta no Ingresso

O `Ingresso.Application` passa a referenciar o `WolverineFx` só por `Wolverine.Attributes`: a consulta que registra o acesso no Kafka precisa de `[NonTransactional]`, como na Seleção e no Portal. O teste de arquitetura do Ingresso continua recusando qualquer outro tipo do Wolverine no domínio e na aplicação.

## Emenda (2026-12-31) — atualização das salas da sessão

`[NonTransactional]` é admitido no tratador de `AtualizarSalasDaSessao`: chamadas ao Google não mantêm transação aberta. Uma transação curta toma posse da sessão com prazo; outra trava e relê a sessão antes de registrar o resultado. A repetição agendada usa `ScheduleRetry`; o teste de arquitetura admite esse tratador. A mudança de horário do evento exige a versão lida (ETag); o cancelamento vale para qualquer versão. A configuração do Meet é conferida por leitura. A fila guarda a mensagem recebida até a seguinte estar guardada.
