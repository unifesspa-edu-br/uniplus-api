namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ResultadoDaChamada;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine.Runtime;
using Wolverine.Transports;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicacaoDoDefinitivoNaFilaTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly RelogioControlado _relogio = new();
    private ResultadoDaChamadaNoHostDeTeste _dados = null!;
    private PublicacaoDoResultadoNoHostDeTeste _publicacao = null!;
    private WebApplicationFactory<HostAssemblyMarker> _api = null!;

    public async Task InitializeAsync()
    {
        _relogio.ParaNo(PublicacaoDoResultadoNoHostDeTeste.Agora);
        _dados = await ResultadoDaChamadaNoHostDeTeste.CriarAsync(fixture);
        _api = fixture.Factory.WithWebHostBuilder(construtor => construtor.ConfigureServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio))));
        _publicacao = new(fixture, _dados, _api);
        await TiposDeAtoSeeder.SemearTiposAsync(
            fixture.Factory.Services, [(ProcessoComResultadoConsolidadoDeTeste.Ato, "Resultado da habilitação", true)]);
    }

    public async Task DisposeAsync()
    {
        await _dados.RemoverConcessoesAsync();
        await _api.DisposeAsync();
    }

    [Fact(DisplayName = "O definitivo publicado pelo host emite o evento, que sai da fila sem ficar pendente")]
    public async Task Publicar_DefinitivoDaChamada_GravaAtoEProcessaEvento()
    {
        ConvocadosDaChamadaDeTeste convocados = await _publicacao.ConvocarAsync(numero: 1, pessoas: 1, comParecer: 1);
        Result<AtoPublicadoDto> preliminar = await _publicacao.PublicarAsync(convocados.Chamada.Id);
        preliminar.IsSuccess.Should().BeTrue(preliminar.Error?.Message);
        DateTimeOffset fim = await _dados.NoBancoAsync(db => db.Set<PrazoDeRecurso>()
            .Where(prazo => prazo.AtoId == preliminar.Value!.AtoId).Select(prazo => prazo.FimExclusivo).SingleAsync());
        _relogio.ParaNo(fim.AddSeconds(1));

        Guid atoId = await PublicarComEscutaPausadaAsync(convocados.Chamada.Id);

        await ConferirAtoAsync(atoId, convocados.Chamada.Id);
        await EsperarAsync(atoId, presente: false);
        (await ContarPendentesAsync(atoId)).Should().Be(0);
    }

    private async Task<Guid> PublicarComEscutaPausadaAsync(Guid chamadaId)
    {
        IListeningAgent[] agentes = [Agente(fixture.Factory.Services), Agente(_api.Services)];
        try
        {
            foreach (IListeningAgent agente in agentes) await agente.StopAndDrainAsync();
            Result<AtoPublicadoDto> resposta = await _publicacao.PublicarDefinitivoAsync(chamadaId);
            resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
            await EsperarAsync(resposta.Value!.AtoId, presente: true);
            return resposta.Value!.AtoId;
        }
        finally
        {
            foreach (IListeningAgent agente in agentes)
                if (agente.Status != ListeningStatus.Accepting) await agente.StartAsync();
        }
    }

    private static IListeningAgent Agente(IServiceProvider servicos) =>
        servicos.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(new Uri("postgresql://domain_events/"))
        ?? throw new InvalidOperationException("A escuta da fila domain-events não foi encontrada.");

    private async Task ConferirAtoAsync(Guid atoId, Guid chamadaId)
    {
        AtoDoProcesso ato = await _dados.NoBancoAsync(db => db.Set<AtoDoProcesso>().AsNoTracking().SingleAsync(item => item.Id == atoId));
        ato.ProcessoSeletivoId.Should().Be(_dados.Processo.Id);
        ato.PublicacaoComContexto!.Contexto!.ChamadaId.Should().Be(chamadaId);
        (await _dados.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>()
            .CountAsync(julgamento => julgamento.AtoId == atoId))).Should().Be(0);
    }

    private Task EsperarAsync(Guid atoId, bool presente) => EsperaPorCondicao.AguardarAsync(
        async _ => presente ? await ContarFilaAsync(atoId) > 0 : await ContarPendentesAsync(atoId) == 0,
        TimeSpan.FromSeconds(30), () => Task.FromResult("O evento não chegou à condição esperada."));

    private async Task<int> ContarFilaAsync(Guid atoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string? tipo = typeof(ResultadoDefinitivoDaChamadaPublicadoEvent).FullName;
        string processo = _dados.Processo.Id.ToString();
        string ato = atoId.ToString();
        return await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM wolverine_queues.wolverine_queue_domain_events
            WHERE message_type = {tipo} AND position(convert_to({processo}, 'UTF8') in body) > 0
                AND position(convert_to({ato}, 'UTF8') in body) > 0
            """).SingleAsync();
    }

    private async Task<int> ContarPendentesAsync(Guid atoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string? tipo = typeof(ResultadoDefinitivoDaChamadaPublicadoEvent).FullName;
        string processo = _dados.Processo.Id.ToString();
        string ato = atoId.ToString();
        return await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM (
                SELECT message_type, body FROM wolverine_queues.wolverine_queue_domain_events
                UNION ALL SELECT message_type, body FROM wolverine.wolverine_incoming_envelopes WHERE status IS DISTINCT FROM 'Handled'
                UNION ALL SELECT message_type, body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT message_type, body FROM wolverine.wolverine_dead_letters
            ) mensagens WHERE message_type = {tipo} AND position(convert_to({processo}, 'UTF8') in body) > 0
                AND position(convert_to({ato}, 'UTF8') in body) > 0
            """).SingleAsync();
    }
}
