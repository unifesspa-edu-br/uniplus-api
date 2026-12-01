namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Wolverine;

[Collection(EncerramentoDoPrazoNoHostColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDoPrazoNoHostTests(EncerramentoDoPrazoNoHostFixture ambiente)
{
    private readonly CenarioDoEncerramentoDoPrazo _cenario = new(ambiente.Banco);
    private InscricaoDbFixture Fixture => ambiente.Banco;
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task Encerrar_PeloBarramento_GravaConsequenciasNaMesmaTransacao()
    {
        await _cenario.PrepararAsync();
        await using CascadingApiFactory baseHost = new(Fixture.ConnectionString);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(baseHost);
        await DespacharAsync(host);
        await ConferirEncerramentoAsync();
    }

    [Fact]
    public async Task Encerrar_FalhaAoGravarEncerramento_DesfazTodasAsAlteracoes()
    {
        await _cenario.PrepararAsync();
        await using CascadingApiFactory baseHost = new(Fixture.ConnectionString);
        int revisao = await RevisaoAsync();
        FalhaAoGravarEncerramento falha = new(_cenario.PreenchimentoId);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(baseHost, falha);
        _ = host.Services;
        Func<Task> acao = () => DespacharAsync(host);
        await acao.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Falha simulada na gravação do encerramento.");
        falha.Interceptou.Should().BeTrue();
        (await RevisaoAsync()).Should().Be(revisao);
        await ConferirDesfeitoAsync();
    }

    private async Task ConferirDesfeitoAsync()
    {
        await using UniPlusDbContext db = Fixture.CreateDbContext();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().BeNull();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().BeNull();
        (await db.ArquivosDaApresentacao.AnyAsync(a => a.Id == _cenario.RemovidoId)).Should().BeTrue();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == _cenario.InscricaoId)).Should().BeFalse();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == ArquivoDaApresentacao.ChaveDefinitivaDe(_cenario.RemovidoId))).Should().BeFalse();
    }

    [Fact]
    public async Task Encerrar_DuasExecucoesConcorrentes_GravaUmaVez()
    {
        await _cenario.PrepararAsync();
        await using CascadingApiFactory baseHost = new(Fixture.ConnectionString);
        await using CascadingApiFactory outraBase = new(Fixture.ConnectionString);
        await using WebApplicationFactory<HostAssemblyMarker> outroHost = CriarHost(outraBase);
        int revisao = await RevisaoAsync();
        PausaNoEncerramento pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(baseHost, pausa);
        _ = host.Services;
        _ = outroHost.Services;
        await ConcorrerAsync(host, outroHost, pausa);
        (await RevisaoAsync()).Should().Be(revisao + 1);
        await ConferirEncerramentoAsync();
    }

    private async Task ConcorrerAsync(WebApplicationFactory<HostAssemblyMarker> primeiroHost,
        WebApplicationFactory<HostAssemblyMarker> segundoHost, PausaNoEncerramento pausa)
    {
        Task primeira = DespacharAsync(primeiroHost);
        try
        {
            await pausa.Aguardando.WaitAsync(Limite);
            await DespacharAsync(segundoHost).WaitAsync(Limite);
        }
        finally
        {
            pausa.Liberar();
        }
        await primeira.WaitAsync(Limite);
    }

    private static WebApplicationFactory<HostAssemblyMarker> CriarHost(CascadingApiFactory host, IInterceptor? interceptor = null) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(new FakeTimeProvider(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1))));
            if (interceptor is not null)
                servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(interceptor));
        }));

    private async Task DespacharAsync(WebApplicationFactory<HostAssemblyMarker> host)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new EncerrarPrazoDoPreenchimentoCommand(_cenario.PreenchimentoId, CenarioDoEncerramentoDoPrazo.Fim));
    }

    private async Task<int> RevisaoAsync()
    {
        await using UniPlusDbContext db = Fixture.CreateDbContext();
        return await db.Inscricoes.Where(i => i.Id == _cenario.InscricaoId).Select(i => i.Revisao).SingleAsync();
    }

    private async Task ConferirEncerramentoAsync()
    {
        await using UniPlusDbContext db = Fixture.CreateDbContext();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ForaDoComprovanteId)).ApresentadoEm.Should().BeNull();
        ArquivoDaApresentacao naoExigido = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.RemovidoId);
        naoExigido.ApresentadoEm.Should().BeNull();
        naoExigido.ApresentacaoId.Should().NotBeNull();
        ArquivoDaApresentacao apresentado = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.RetiradoId);
        apresentado.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        apresentado.ApresentacaoId.Should().NotBeNull();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == ArquivoDaApresentacao.ChaveDefinitivaDe(_cenario.RemovidoId))).Should().BeFalse();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == _cenario.InscricaoId)).Should().BeFalse();
    }
}

internal sealed class FalhaAoGravarEncerramento(Guid preenchimentoId) : ISaveChangesInterceptor
{
    public bool Interceptou { get; private set; }

    public ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context?.ChangeTracker.Entries<PreenchimentoDoFormularioRecord>().Any(e => e.Entity.Id == preenchimentoId && e.Entity.PrazoEncerradoNoFim != null) == true)
        {
            Interceptou = true;
            throw new InvalidOperationException("Falha simulada na gravação do encerramento.");
        }
        return ValueTask.FromResult(result);
    }
}

internal sealed class PausaNoEncerramento : IDbCommandInterceptor
{
    private readonly TaskCompletionSource _aguardando = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _liberada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _interceptou;
    public Task Aguardando => _aguardando.Task;
    public void Liberar() => _liberada.TrySetResult();

    public async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("UPDATE selecao.inscricoes", StringComparison.OrdinalIgnoreCase)
            && command.CommandText.Contains("revisao", StringComparison.OrdinalIgnoreCase)
            && Interlocked.Exchange(ref _interceptou, 1) == 0)
        {
            _aguardando.TrySetResult();
            await _liberada.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
        }
        return result;
    }
}
