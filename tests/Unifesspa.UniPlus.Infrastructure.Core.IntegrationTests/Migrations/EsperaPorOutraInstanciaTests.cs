namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// Duas instâncias que preparam o mesmo banco: a segunda espera a primeira pelo prazo próprio dessa espera, e não pelo prazo
/// padrão dos comandos.
/// </summary>
public sealed class EsperaPorOutraInstanciaTests : IAsyncLifetime
{
    private static readonly TimeSpan LimiteDeSeguranca = TimeSpan.FromSeconds(60);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine")
        .WithUsername("uniplus_test")
        .WithPassword("uniplus_test")
        .Build();

    private readonly TaskCompletionSource _primeiraComecou = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberarAPrimeira = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact(DisplayName = "A segunda instância espera a primeira por mais tempo que o prazo dos comandos e termina sem erro")]
    public async Task Preparar_PrimeiraDemoraMaisQueOPrazoDosComandos_SegundaEsperaETermina()
    {
        await using ServiceProvider primeira = Instancia(SegurarAsync);
        await using ServiceProvider segunda = Instancia(NadaAFazerAsync, prazoDosComandos: 1);
        Task daPrimeira = await ComecarAPrimeiraAsync(primeira);

        Task daSegunda = IniciarAsync(segunda);
        await EsperarABloqueadaAsync(daSegunda, "interval '2 seconds'");
        _liberarAPrimeira.SetResult();

        Func<Task> ambas = () => Task.WhenAll(daPrimeira, daSegunda).WaitAsync(LimiteDeSeguranca);
        await ambas.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "Esgotado o prazo, a mensagem diz o que esperava, por quanto tempo e qual opção muda o prazo; a próxima instância termina")]
    public async Task Preparar_PrazoEsgotado_DizOMotivoENaoPrendeATrava()
    {
        await using ServiceProvider primeira = Instancia(SegurarAsync);
        await using ServiceProvider segunda = Instancia(NadaAFazerAsync, espera: "00:00:01");
        Task daPrimeira = await ComecarAPrimeiraAsync(primeira);

        Func<Task> preparar = () => IniciarAsync(segunda).WaitAsync(LimiteDeSeguranca);

        InvalidOperationException falha = (await preparar.Should().ThrowAsync<InvalidOperationException>()).Which;
        falha.Message.Should().Contain("00:00:01").And.Contain("outra instância terminar de aplicar as migrations")
            .And.Contain("UniPlus:Migrations:EsperaMaximaPorOutraInstancia");
        falha.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        await ConferirQueATravaFicouLivreAsync(daPrimeira);
    }

    [Fact(DisplayName = "Cancelada durante a espera, a segunda instância encerra logo, com a primeira ainda preparando, e não prende a trava")]
    public async Task Preparar_CanceladaDuranteAEspera_NaoPrendeATrava()
    {
        using CancellationTokenSource cancelamento = new();
        await using ServiceProvider primeira = Instancia(SegurarAsync);
        await using ServiceProvider segunda = Instancia(NadaAFazerAsync);
        Task daPrimeira = await ComecarAPrimeiraAsync(primeira);
        Task daSegunda = IniciarAsync(segunda, cancelamento.Token);
        await EsperarABloqueadaAsync(daSegunda, "interval '0'");

        await cancelamento.CancelAsync();

        Func<Task> esperar = () => daSegunda.WaitAsync(TimeSpan.FromSeconds(5));
        await esperar.Should().ThrowAsync<OperationCanceledException>();
        daPrimeira.IsCompleted.Should().BeFalse();
        await ConferirQueATravaFicouLivreAsync(daPrimeira);
    }

    [Fact(DisplayName = "Se a primeira instância perde a conexão, a segunda toma a trava e termina")]
    public async Task Preparar_PrimeiraPerdeAConexao_SegundaTomaATravaETermina()
    {
        await using ServiceProvider primeira = Instancia(SegurarAsync);
        await using ServiceProvider segunda = Instancia(NadaAFazerAsync);
        Task daPrimeira = await ComecarAPrimeiraAsync(primeira);
        Task daSegunda = IniciarAsync(segunda);
        await EsperarABloqueadaAsync(daSegunda, "interval '0'");

        await EncerrarQuemTemATravaAsync();

        await daSegunda.WaitAsync(LimiteDeSeguranca);
        daPrimeira.IsCompleted.Should().BeFalse();
        _liberarAPrimeira.SetResult();
        await daPrimeira.WaitAsync(LimiteDeSeguranca);
    }

    [Fact(DisplayName = "O prazo da espera por outra instância não chega às conexões da aplicação")]
    public async Task Preparar_ComPrazoConfigurado_NaoMudaOPrazoDosDemaisComandos()
    {
        string? prazo = null;
        await using ServiceProvider instancia = Instancia(async (servicos, cancelamento) =>
        {
            await using AsyncServiceScope escopo = servicos.CreateAsyncScope();
            prazo = await escopo.ServiceProvider.GetRequiredService<ContextoSemMigrations>().Database
                .SqlQuery<string>($"SELECT current_setting('lock_timeout') AS \"Value\"").SingleAsync(cancelamento);
        });

        await IniciarAsync(instancia).WaitAsync(LimiteDeSeguranca);

        prazo.Should().Be("0");
    }

    private static Task NadaAFazerAsync(IServiceProvider servicos, CancellationToken cancelamento) => Task.CompletedTask;

    private static Task IniciarAsync(ServiceProvider instancia, CancellationToken cancelamento = default) =>
        instancia.GetServices<IHostedService>().Single().StartAsync(cancelamento);

    private async Task SegurarAsync(IServiceProvider servicos, CancellationToken cancelamento)
    {
        _primeiraComecou.SetResult();
        await _liberarAPrimeira.Task.WaitAsync(LimiteDeSeguranca, cancelamento);
    }

    private async Task<Task> ComecarAPrimeiraAsync(ServiceProvider primeira)
    {
        Task preparacao = IniciarAsync(primeira);
        await Task.WhenAny(preparacao, _primeiraComecou.Task).WaitAsync(LimiteDeSeguranca);
        _primeiraComecou.Task.IsCompleted.Should().BeTrue();
        return preparacao;
    }

    private async Task ConferirQueATravaFicouLivreAsync(Task daPrimeira)
    {
        _liberarAPrimeira.SetResult();
        await daPrimeira.WaitAsync(LimiteDeSeguranca);
        await using ServiceProvider terceira = Instancia(NadaAFazerAsync);
        await IniciarAsync(terceira).WaitAsync(LimiteDeSeguranca);
    }

    // O tempo de bloqueio é medido pelo relógio do banco.
    private async Task EsperarABloqueadaAsync(Task preparacao, string ha)
    {
        using CancellationTokenSource limite = new(LimiteDeSeguranca);
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync(limite.Token);
        await using NpgsqlCommand comando = new(
            $"""
            SELECT count(*) FROM pg_stat_activity
            WHERE wait_event = 'advisory' AND application_name = 'uniplus-preparacao-do-banco' AND clock_timestamp() - query_start > {ha}
            """, conexao);
        while ((long)(await comando.ExecuteScalarAsync(limite.Token))! == 0)
        {
            preparacao.IsCompleted.Should().BeFalse("a segunda instância deve continuar à espera da primeira");
            await Task.Delay(50, limite.Token);
        }
    }

    private async Task EncerrarQuemTemATravaAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SELECT count(pg_terminate_backend(pid)) FROM pg_locks WHERE locktype = 'advisory' AND granted", conexao);
        (await comando.ExecuteScalarAsync()).Should().Be(1L);
    }

    private ServiceProvider Instancia(
        Func<IServiceProvider, CancellationToken, Task> etapaPosterior, string espera = "00:01:00", int prazoDosComandos = 30)
    {
        string cadeia = new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { CommandTimeout = prazoDosComandos }.ConnectionString;
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection([new("UniPlus:Migrations:EsperaMaximaPorOutraInstancia", espera)])
            .Build()));
        servicos.AddDbContext<ContextoSemMigrations>(opcoes => opcoes.UseNpgsql(cadeia));
        servicos.AddDbContextMigrationsOnStartup<ContextoSemMigrations>([], etapaPosterior);
        return servicos.BuildServiceProvider();
    }

    private sealed class ContextoSemMigrations(DbContextOptions<ContextoSemMigrations> opcoes) : DbContext(opcoes);
}
