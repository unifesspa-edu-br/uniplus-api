namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class ConcorrenciaDoDescarteDaCorrecaoEndpointTests(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Descartar_SalvamentoConcorrenteComMesmaRevisao_RecusaDescarte()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        using HttpResponseMessage leitura = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Get, processo, null, true);
        using JsonDocument json = JsonDocument.Parse(await leitura.Content.ReadAsStringAsync());
        object pedido = InscricaoPelaBordaDeTeste.PedidoDeEnvio(json.RootElement);
        await ConferirDisputaAsync(processo, pedido, leitura.Headers.ETag!.Tag);
    }

    private async Task ConferirDisputaAsync(Guid processo, object pedido, string etag)
    {
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComPausa(pausa);
        Task<HttpResponseMessage> descarte = _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Delete, processo, null, true, sufixo: "/correcao-pendente", host: host);
        try
        {
            await pausa.Aguardando.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            await ConferirSalvamentoAsync(processo, pedido, etag);
            pausa.Liberar();
            using HttpResponseMessage recusado = await descarte.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            recusado.StatusCode.Should().Be(HttpStatusCode.Conflict, await recusado.Content.ReadAsStringAsync());
            _apoio.ConferirArquivoDaCorrecao(processo);
        }
        finally { pausa.Liberar(); }
    }

    private async Task ConferirSalvamentoAsync(Guid processo, object pedido, string etag)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComGeoQueConfirma();
        using HttpResponseMessage salvo = await _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Put, processo, pedido, true, etag, host: host)
            .WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
        salvo.StatusCode.Should().Be(HttpStatusCode.OK, await salvo.Content.ReadAsStringAsync());
    }
}
