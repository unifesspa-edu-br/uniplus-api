namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos.CenarioDaVotacaoPelaApi;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisoesComInstantesDiferentesTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Decidir_SegundoPedidoComInstanteAnterior_RecusaEConservaUmaDecisao()
    {
        await using CenarioDaVotacaoPelaApi cenario = await CriarAsync(fixture, materia: TipoMotivoDeDecisao.AnaliseDocumental);
        Guid proposta = await cenario.ProporEAprovarAsync();
        Guid motivo = await cenario.EscolherMotivoAsync();
        DateTimeOffset anterior = DateTimeOffset.UtcNow;
        RelogioObservado relogio = new(anterior);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(relogio);
        using HttpClient cliente = host.CreateClient();
        await using WebApplicationFactory<HostAssemblyMarker> hostAdiantado = CriarHost(new RelogioFixo(anterior.AddMinutes(1)));
        using HttpClient clienteAdiantado = hostAdiantado.CreateClient();
        relogio.Armar();
        await ConferirPedidosAsync(cenario, host, hostAdiantado, relogio, proposta, motivo);
    }

    private async Task ConferirPedidosAsync(CenarioDaVotacaoPelaApi cenario, WebApplicationFactory<HostAssemblyMarker> host,
        WebApplicationFactory<HostAssemblyMarker> hostAdiantado, RelogioObservado relogio, Guid proposta, Guid motivo)
    {
        await using SessaoQueRetemProcessoOuRascunho trava = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(
            fixture.ConnectionString, cenario.Processo.ProcessoId);
        Task<HttpResponseMessage> primeiro = cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/decisao", cenario.Presidencia,
            new { propostaId = proposta, motivoId = motivo, justificativa = CenarioDaVotacaoPelaApi.Justificativa }, api: hostAdiantado);
        await trava.AguardarOperacaoEsperandoAsync();
        Task<HttpResponseMessage> segundo = cenario.EnviarAsync(HttpMethod.Post, $"{cenario.Rota}/decisao", cenario.Vice,
            new { propostaId = proposta, motivoId = motivo, justificativa = CenarioDaVotacaoPelaApi.Justificativa }, api: host);
        await relogio.Consultado.Task.WaitAsync(TimeSpan.FromSeconds(30));
        await trava.AguardarOperacoesEsperandoAsync(2);
        await trava.LiberarAsync();
        JsonElement recibo = await LerAsync(primeiro, HttpStatusCode.Created);
        await ExigirRecusaAsync(segundo, HttpStatusCode.Conflict, JulgamentoDeRecursoErrorCodes.JulgamentoConcluido);
        await ExigirDecisaoUnicaAsync(cenario, recibo, relogio.Instante);
    }

    private async Task ExigirDecisaoUnicaAsync(CenarioDaVotacaoPelaApi cenario, JsonElement recibo, DateTimeOffset anterior)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<DecisaoDeRecurso> decisoes = await banco.Set<DecisaoDeRecurso>().AsNoTracking()
            .Where(decisao => decisao.JulgamentoId == cenario.Julgamento.Id).ToListAsync();
        decisoes.Should().ContainSingle().Which.Id.Should().Be(recibo.GetProperty("id").GetGuid());
        decisoes[0].DecididaEm.Should().BeAfter(anterior);
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(TimeProvider relogio) => fixture.Factory.WithWebHostBuilder(
        construtor => construtor.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(relogio))));

    private sealed class RelogioObservado(DateTimeOffset instante) : TimeProvider
    {
        internal DateTimeOffset Instante { get; } = instante;
        internal TaskCompletionSource Consultado { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal void Armar() => Consultado = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override DateTimeOffset GetUtcNow()
        {
            Consultado.TrySetResult();
            return Instante;
        }
    }
}
