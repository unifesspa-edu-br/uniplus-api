namespace Unifesspa.UniPlus.Host.IntegrationTests;

using System.Diagnostics.CodeAnalysis;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Observability;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// Prova de boot do monólito modular (P4 em runtime): o composition root sobe
/// como um processo único e, no <c>StartAsync</c>, a preparaÃ§Ã£o do banco (scripts, a
/// migration única e as etapas dos módulos) cria os schemas no banco <c>uniplus</c> e
/// o Wolverine provisiona o outbox no schema <c>wolverine</c> — tudo sobre a MESMA connection.
/// </summary>
/// <remarks>
/// O dado de a fixture conseguir resolver serviços do host (boot bem-sucedido) já
/// prova que o <c>MigrationHostedService</c> e o runtime Wolverine iniciaram
/// sem conflito (o entry point é único). Este teste fecha o ciclo afirmando que os schemas esperados
/// materializaram.
/// </remarks>
[Collection(MonolitoHostCollection.Name)]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit exige tipo de teste público.")]
public sealed class BootDoMonolitoTests
{
    private readonly MonolitoPostgresFixture _fixture;

    public BootDoMonolitoTests(MonolitoPostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory(DisplayName = "Boot do monólito cria os 5 schemas de módulo + wolverine no banco único")]
    [InlineData("configuracao")]
    [InlineData("organizacao")]
    [InlineData("selecao")]
    [InlineData("ingresso")]
    [InlineData("publicacoes")]
    [InlineData("wolverine")]
    public async Task Boot_CriaSchemaEsperado(string schema)
    {
        IReadOnlyCollection<string> schemas = await ListarSchemasAsync();

        schemas.Should().Contain(
            schema,
            "a preparaÃ§Ã£o do banco (módulos) e o AutoBuildMessageStorageOnStartup (Wolverine) "
            + "devem materializar o schema no boot do processo único");
    }

    [Fact(DisplayName = "Schemas de módulo coexistem no MESMO banco (schema-por-módulo)")]
    public async Task Boot_SchemasDeModuloCoexistemNoMesmoBanco()
    {
        IReadOnlyCollection<string> schemas = await ListarSchemasAsync();

        schemas.Should().Contain(["configuracao", "organizacao", "selecao", "ingresso", "publicacoes"],
            "os 5 módulos compartilham o banco `uniplus`, isolados por schema (não por banco)");
    }

    [Fact]
    public void Boot_ObservabilidadeDesligada_NaoRegistraProvedores()
    {
        IServiceProvider servicos = _fixture.Factory.Services;
        IConfiguration configuracao = servicos.GetRequiredService<IConfiguration>();

        configuracao.GetValue<bool?>(OpenTelemetryConfiguration.EnabledConfigurationKey).Should().BeFalse();
        servicos.GetService<TracerProvider>().Should().BeNull();
        servicos.GetService<MeterProvider>().Should().BeNull();
    }

    private async Task<IReadOnlyCollection<string>> ListarSchemasAsync()
    {
        await using AsyncServiceScope scope = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        return await dbContext.Database
            .SqlQueryRaw<string>("SELECT schema_name AS \"Value\" FROM information_schema.schemata")
            .ToListAsync(CancellationToken.None);
    }
}
