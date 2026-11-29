using JasperFx;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

using Serilog;

using Unifesspa.UniPlus.Infrastructure.Core.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.Cors;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;
using Unifesspa.UniPlus.Infrastructure.Core.Hosting;
using Unifesspa.UniPlus.Infrastructure.Core.Logging;
using Unifesspa.UniPlus.Infrastructure.Core.Messaging;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.ReverseProxy;
using Unifesspa.UniPlus.Infrastructure.Core.Routing;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Portal.API;
using Unifesspa.UniPlus.Portal.API.Errors;
using Unifesspa.UniPlus.Portal.Application;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;
using Unifesspa.UniPlus.Portal.Infrastructure;
using Unifesspa.UniPlus.Portal.Infrastructure.Origens;
using Unifesspa.UniPlus.Portal.Infrastructure.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Relógio único do processo: instantes em microssegundos, como o banco os persiste.
builder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider>(RelogioEmMicrossegundos.DoSistema));

// service.name canônico — ver explicação em Selecao.API/Program.cs. Single
// source of truth em UniPlusServiceNames evita drift entre logs e traces.
const string nomeServicoPortal = UniPlusServiceNames.Portal;

builder.Host.UseSerilog((context, loggerConfig) =>
    loggerConfig.ConfigurarSerilog(context.Configuration, nomeServicoPortal));

// Confere os códigos dos enums de todo projeto do Uni+ que a Portal alcança, antes de o host iniciar o servidor HTTP e o
// runtime do Wolverine (ADR-0176).
builder.Services.AddConferenciaDosEnumsDeContrato(typeof(Program).Assembly);

builder.Services.AddControllers();

// Controllers e Minimal APIs têm pipelines JSON distintos; o método configura os dois.
builder.Services.AddUniPlusJsonOptions();

builder.Services.AddEndpointsApiExplorer();
// OpenAPI 3.1 (ADR-0030) — documento nomeado por módulo + transformers Uni+
// (info, operation, schema). Spec exposto em /openapi/portal.json.
builder.Services.AddUniPlusOpenApi(PortalApiAssemblyMarker.ModuleName, builder.Configuration);

// Resolve os prefixos de endpoints de acordo com seu módulo,
// evitando que os controllers precisem declarar [Route("api/{module}")].
builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(
    options => options.Conventions.Add(new ModuleRoutePrefixConvention()));

builder.Services.AddSingleton<IDomainErrorRegistration, PortalDomainErrorRegistration>();
builder.Services.AddDomainErrorMapper(builder.Configuration);

builder.Services.AddOidcAuthentication(builder.Configuration, builder.Environment);
builder.Services.AddCorrelationIdAccessor();
builder.Services.AddRequestLogging(builder.Configuration);

// Observabilidade (ADR-0018) — ver explicação em Selecao.API/Program.cs.
builder.Services.AdicionarObservabilidade(nomeServicoPortal, builder.Configuration, builder.Environment);

// AddPortalInfrastructure resolve a connection string via IConfiguration
// injetada no factory do AddDbContext — simetria com Selecao/Ingresso (#204).
builder.Services.AddPortalApplication();
builder.Services.AddPortalInfrastructure();

// Origens da página pública do certame — contrato público de Seleção e consulta unificada de atos
// de Publicações (ADR-0131). Configuração obrigatória, validada na subida.
builder.Services.AddPortalOrigens(builder.Configuration);

// Migrations EF Core do módulo Portal aplicadas no host StartAsync via IHostedService —
// pareado com AutoBuildMessageStorageOnStartup do Wolverine (issue #344). Como hosted
// service, o registro é filtrável por test factories que sobem o pipeline HTTP sem
// Postgres real (ver ApiFactoryBase). Idempotente; banco já migrado é no-op.
//
// INVARIANTE (#419): registrado antes de UseWolverineOutboxCascading +
// AddWolverineMessaging — mesma justificativa do Selecao.API. Fitness em
// tests/Unifesspa.UniPlus.ArchTests/Hosting/MigrationBeforeWolverineRuntimeOrderTests
// cobre os 3 entry points.
builder.Services.AddDbContextMigrationsOnStartup<PortalDbContext>();

// Wolverine como backbone CQRS/messaging com outbox transacional —
// ver ADR-0003, ADR-0004 e ADR-0005. Os handlers da camada Application
// são descobertos a partir do assembly dela; não há rotas de publicação
// porque a Portal não publica domain events.
builder.Host.UseWolverineOutboxCascading(
    builder.Configuration,
    connectionStringName: "PortalDb",
    configureRouting: opts =>
    {
        // O Wolverine procura o código dos handlers no assembly do executável (ADR-0180).
        opts.ApplicationAssembly = typeof(Program).Assembly;
        opts.Discovery.IncludeAssembly(typeof(PortalApplicationAssemblyMarker).Assembly);

        // Trocados em teste; o código gerado deve buscá-los no contêiner (ADR-0180).
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IContratoPublicoDoCertame>();
        opts.CodeGeneration.AlwaysUseServiceLocationFor<IRegistroDeAtosDoCertame>();
    });
builder.Services.AddWolverineMessaging();

builder.Services.AddReverseProxyConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddCorsConfiguration(builder.Configuration, builder.Environment);
builder.Services.AddLimiteDoCorpoDaRequisicao(builder.Configuration);
builder.Services.AddUniPlusStorage(builder.Configuration, builder.Environment);
builder.Services.AddUniPlusCache(builder.Configuration, builder.Environment);

// A prontidão responde por quem a Portal serve (ADR-0131): entra o que alguma rota servida
// precisa para responder. Hoje as rotas são sessão e perfil (JWT validado contra o provedor de
// identidade) e o ping, que não tocam banco, cache, armazenamento nem mensageria — por isso a
// Portal não registra AddUniPlusHealthChecks, e a única verificação de prontidão é a do provedor
// de identidade, registrada por AddOidcAuthentication. O banco é exercido só no arranque
// (migrations); as origens consultadas por rede respondem na própria resposta do endpoint, não
// na sonda. Uma rota nova que dependa de uma dessas peças traz a verificação correspondente.

// Papel deste processo quanto às migrations (ADR-0127), pelas mesmas razões do host: o
// callback compartilhado do Wolverine já respeita o modo, e sem tratá-lo aqui o Portal teria
// `Skip` desligando o provisionamento da mensageria enquanto ainda aplicaria as migrations EF,
// e `ApplyAndExit` subindo o servidor HTTP sem nunca encerrar.
MigrationExecutionMode modoDeMigration = builder.Configuration.LerModoDeMigration();
builder.Services.ConfigurarModoDeMigration(modoDeMigration);

WebApplication app = builder.Build();

if (modoDeMigration == MigrationExecutionMode.ApplyAndExit)
{
    return await app.AplicarMigrationsEEncerrarAsync().ConfigureAwait(false);
}

// Valida antes de o executor JasperFx poder descartar o contêiner durante uma falha de subida.
_ = app.Services.GetRequiredService<IOptions<OrigensOptions>>().Value;

// Antes de tudo: o log de request e toda URL absoluta emitida adiante dependem do
// scheme original, que só existe no header que o proxy manda.
app.UseReverseProxyConfiguration();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseRespostaDaRequisicaoSemOperacao();
app.UseCorsConfiguration();
app.UseLimiteDoCorpoDaRequisicao();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapOpenApi(DocumentoDoContratoPublicado.Rota).AllowAnonymous();
// Na Portal, a prontidão agrega só o provedor de identidade (ver o registro acima).
app.MapUniPlusHealthChecks();

return await app.RunJasperFxCommands(args).ConfigureAwait(false);

// Required for WebApplicationFactory<Program> in integration tests; CA1515
// suppression lives in GlobalSuppressions.cs, not inline.
public partial class Program;
