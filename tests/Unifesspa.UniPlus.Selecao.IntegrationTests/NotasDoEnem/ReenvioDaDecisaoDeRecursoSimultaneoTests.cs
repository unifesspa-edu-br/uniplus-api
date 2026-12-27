namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ReenvioDaDecisaoDeRecursoSimultaneoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Dois reenvios simultâneos aplicam a decisão uma vez")]
    public async Task Reenviar_DuasChavesSimultaneas_AplicaUmaVez()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using WebApplicationFactory<HostAssemblyMarker> hostComEspera = EsperaPelaTravaNoHost.Derivar(host);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        JsonElement[] respostas = await DisputarReenviosAsync(hostComEspera, cenario, evento);
        respostas.Select(r => r.GetProperty("resultado").GetProperty("codigo").GetString()).Should().BeEquivalentTo("APLICADA", "JA_APLICADA");
        respostas.Select(r => r.GetProperty("causa").ValueKind).Should().OnlyContain(tipo => tipo == JsonValueKind.Null);
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 2);
    }

    private async Task<JsonElement[]> DisputarReenviosAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario,
        DecisaoDeRecursoSobreNotaEvent evento)
    {
        await using TransacaoDoRepositorio transacao = await TransacaoDoRepositorio.IniciarAsync(fixture.Factory.Services, EsperaPelaTravaNoHost.EsperaLonga);
        await transacao.Processos.TravarSemImpedirLinhasFilhasAsync(cenario.Processo.ProcessoId);
        Task<JsonElement>[] pedidos = [ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()),
            ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString())];
        try
        {
            await AguardarDoisReenviosAsync();
        }
        finally
        {
            await transacao.Banco.Database.RollbackTransactionAsync();
            await Task.WhenAll(pedidos);
        }
        return await Task.WhenAll(pedidos);
    }

    private Task AguardarDoisReenviosAsync() => EsperaPorCondicao.AguardarAsync(
        async prazo => await _apoio.NoBancoAsync(db => db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM pg_stat_activity
            WHERE datname = current_database() AND wait_event_type = 'Lock'
              AND query LIKE '%selecao.processos_seletivos%FOR NO KEY UPDATE%'
            """).SingleAsync(prazo)) == 2,
        TimeSpan.FromSeconds(15), () => Task.FromResult("Os dois reenvios não esperaram na linha do processo."));

    [Fact(DisplayName = "O reenvio espera a aplicação automática e encontra a decisão aplicada")]
    public async Task Reenviar_AplicacaoEmAndamento_EsperaConfirmacao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await using WebApplicationFactory<HostAssemblyMarker> hostComEspera = EsperaPelaTravaNoHost.Derivar(host);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await AplicarAntesDoReenvioAsync(host, hostComEspera, cenario, evento);
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 1);
    }

    private async Task AplicarAntesDoReenvioAsync(WebApplicationFactory<HostAssemblyMarker> host,
        WebApplicationFactory<HostAssemblyMarker> hostComEspera, Cenario cenario, DecisaoDeRecursoSobreNotaEvent evento)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await banco.Database.BeginTransactionAsync();
        int pid = ApoioDoBloqueioDaBanca.PidDoBackend(banco);
        await AplicarAsync(escopo.ServiceProvider, evento);
        Task<System.Text.Json.JsonElement> pedido = ReenviarAsync(hostComEspera, cenario, evento.DecisaoId, Guid.NewGuid().ToString());
        await ConfirmarDepoisDaEsperaAsync(transacao, pid, pedido);
    }

    private async Task ConfirmarDepoisDaEsperaAsync(IDbContextTransaction transacao, int pid, Task<System.Text.Json.JsonElement> pedido)
    {
        bool confirmada = false;
        try
        {
            await AguardarReenvioAsync(pid);
            await transacao.CommitAsync();
            confirmada = true;
        }
        finally
        {
            await transacao.DisposeAsync();
            System.Text.Json.JsonElement resposta = await pedido;
            if (confirmada) ConferirResultado(resposta, "JA_APLICADA");
        }
    }

    private Task AguardarReenvioAsync(int pid) => EsperaPorCondicao.AguardarAsync(
        async prazo => await EstadoDaRetificacaoNoBanco.SessoesEsperandoAsync(fixture.Factory.Services, pid,
            "%selecao.processos_seletivos%FOR NO KEY UPDATE%", null, true, false, prazo) > 0,
        TimeSpan.FromSeconds(15), () => Task.FromResult("O reenvio não esperou a aplicação na linha do processo."));

    [Fact(DisplayName = "A mensagem recebida após o reenvio não aplica a nota novamente")]
    public async Task Processar_MensagemAposReenvio_NaoRepeteAplicacao()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent evento = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        ConferirResultado(await ReenviarAsync(host, cenario, evento.DecisaoId, Guid.NewGuid().ToString()), "APLICADA");
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, evento);
        await ConferirEfeitosAsync(host, evento, 1, 5, 1, 1);
    }
}
