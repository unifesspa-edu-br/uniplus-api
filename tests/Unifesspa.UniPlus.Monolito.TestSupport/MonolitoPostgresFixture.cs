namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using System.Diagnostics.CodeAnalysis;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// Fixture base genérica que provisiona um Postgres efêmero (Testcontainers) com o
/// banco único <c>uniplus</c> e sobe a <b>API UniPlus</b> com Wolverine habilitado —
/// migrations on startup criam os 6 schemas de módulo e o Wolverine provisiona o
/// outbox (schema <c>wolverine</c>). É a base das suítes de endpoint dos módulos
/// (que agora rodam contra o monólito real).
/// </summary>
/// <typeparam name="TFactory">
/// Tipo concreto da factory. Permite que suítes especializem o composition root de
/// teste (ex.: <c>CascadingApiFactory</c> adiciona um coletor de domain events) sem
/// duplicar o ciclo de vida do container nem o gerenciamento das env vars. O default
/// não-genérico <see cref="MonolitoPostgresFixture"/> usa <see cref="MonolitoApiFactory"/>.
/// </typeparam>
/// <remarks>
/// A connection string <c>UniPlusDb</c> é injetada via env var (duplo underscore) <em>e</em>
/// via <c>ConfigureAppConfiguration</c> na factory, apontando para o container. Suítes derivam esta fixture numa <c>[CollectionDefinition]</c> com
/// <c>DisableParallelization=true</c> para proteger as env vars process-wide.
/// </remarks>
[SuppressMessage(
    "Reliability",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "Disposable resources released by IAsyncLifetime.DisposeAsync — xUnit invoca deterministicamente.")]
public abstract class MonolitoPostgresFixtureBase<TFactory> : IAsyncLifetime
    where TFactory : MonolitoApiFactory
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("uniplus")
        .WithUsername("uniplus_test")
        .WithPassword("uniplus_test")
        .WithEnvironment("POSTGRES_HOST_AUTH_METHOD", "scram-sha-256")
        .Build();

    private readonly AmbienteDoHostDoMonolito _ambiente = new();
    private TFactory? _factory;

    public string ConnectionString => _postgres.GetConnectionString();

    public TFactory Factory =>
        _factory ?? throw new InvalidOperationException(
            "Factory ainda não inicializada. InitializeAsync deve rodar antes do primeiro teste.");

    /// <summary>
    /// Cria a factory concreta apontando para o Postgres efêmero. Implementações
    /// devem habilitar o Wolverine (<c>wolverineEnabled: true</c>) — esta fixture
    /// existe justamente para exercitar migrations + outbox.
    /// </summary>
    protected abstract TFactory CreateFactory(string connectionString);

    /// <summary>
    /// Sobe dependências extras (ex.: servidor de captura de e-mail) ANTES de o host existir,
    /// para que <see cref="CreateFactory"/> já conheça os endereços delas.
    /// </summary>
    protected virtual Task IniciarDependenciasAsync() => Task.CompletedTask;

    protected virtual void ConfigurarAmbiente(AmbienteDoHostDoMonolito ambiente) { }

    protected virtual Task EncerrarDependenciasAsync() => Task.CompletedTask;

    public virtual async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _ambiente.IniciarAsync(), IniciarDependenciasAsync()).ConfigureAwait(false);
        _ambiente.Configurar(ConnectionString);

        try
        {
            ConfigurarAmbiente(_ambiente);
            await IniciarFactoryAsync().ConfigureAwait(false);
        }
        catch
        {
            await _ambiente.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Dependências extras (ex.: Mailpit) são liberadas mesmo se um dos Dispose anteriores lançar:
    /// contêiner órfão sobrevive à suíte.
    /// </summary>
    public async Task DisposeAsync()
    {
        try
        {
            await LiberarAsync().ConfigureAwait(false);
        }
        finally
        {
            await EncerrarDependenciasAsync().ConfigureAwait(false);
        }
    }

    private async Task IniciarFactoryAsync()
    {
        _factory = CreateFactory(ConnectionString);

        // Força o boot (build + StartAsync): migrations criam os schemas e o
        // Wolverine provisiona o outbox.
        _ = _factory.Services;

        await AprovarOCatalogoSemeadoAsync(_factory.Services).ConfigureAwait(false);
    }

    private async Task LiberarAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync().ConfigureAwait(false);
        }

        await _ambiente.DisposeAsync().ConfigureAwait(false);
        await _postgres.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// A semente do catálogo nasce pendente de aprovação da proteção de dados (ADR-0153), e o processo só publica
    /// proteção aprovada. As suítes que publicam sobre o catálogo semeado partem dele aprovado, como depois da
    /// conferência da proteção de dados; as que exercitam o circuito de aprovação criam os próprios itens.
    /// </summary>
    private static async Task AprovarOCatalogoSemeadoAsync(IServiceProvider services)
    {
        await using AsyncServiceScope escopo = services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();

        await contexto.Database.ExecuteSqlRawAsync(
            "UPDATE configuracao.dados_do_candidato SET protecao_situacao = 'APROVADA'").ConfigureAwait(false);
        await contexto.Database.ExecuteSqlRawAsync(
            "UPDATE configuracao.tipos_de_documento SET protecao_situacao = 'APROVADA'").ConfigureAwait(false);
    }
}

/// <summary>
/// Fixture base padrão das suítes de endpoint dos módulos: provisiona Postgres
/// efêmero e sobe a API UniPlus via <see cref="MonolitoApiFactory"/>. Suítes que
/// precisam de um composition root especializado derivam diretamente de
/// <see cref="MonolitoPostgresFixtureBase{TFactory}"/>.
/// </summary>
public class MonolitoPostgresFixture : MonolitoPostgresFixtureBase<MonolitoApiFactory>
{
    protected override MonolitoApiFactory CreateFactory(string connectionString) =>
        new(connectionString, wolverineEnabled: true);
}
