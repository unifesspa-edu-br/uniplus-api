namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;

[Collection(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.ColecaoInstantesEmResiduo.Name)]
public sealed class ConcorrenciaDoDescarteDaCorrecaoEndpointTests(Unifesspa.UniPlus.Selecao.IntegrationTests.InstantesEmMicrossegundos.InstantesEmResiduoFixture fixture)
{
    private readonly ApoioDaInscricaoEnviadaNoEndpoint _apoio = new(fixture);

    [Fact]
    public async Task Descartar_RetiradaConcorrenteComMesmaRevisao_RecusaDescarte()
    {
        (Guid processo, Guid exigencia) = await _apoio.PrepararInscricaoEnviadaAsync();
        await _apoio.IniciarEConfirmarCorrecaoAsync(processo, exigencia);
        Guid arquivoEnviado = _apoio.ArquivoEnviado(processo);
        await ConferirDisputaAsync(processo, arquivoEnviado);
    }

    private async Task ConferirDisputaAsync(Guid processo, Guid arquivoEnviado)
    {
        PausaNoAvancoDaRevisao pausa = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = _apoio.HostComPausa(pausa);
        Task<HttpResponseMessage> descarte = _apoio.Processo.EnviarComoCandidatoAsync(HttpMethod.Delete, processo, null, true, sufixo: "/correcao-pendente", host: host);
        try
        {
            await pausa.Aguardando.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            using HttpResponseMessage retirada = await _apoio.RetirarAsync(processo, arquivoEnviado).WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
            pausa.Liberar();
            using HttpResponseMessage recusado = await descarte.WaitAsync(ApoioDaInscricaoEnviadaNoEndpoint.PrazoDaConcorrencia);
            recusado.StatusCode.Should().Be(HttpStatusCode.Conflict, await recusado.Content.ReadAsStringAsync());
            _apoio.ConferirArquivoDaCorrecao(processo);
        }
        finally { pausa.Liberar(); }
    }

}
