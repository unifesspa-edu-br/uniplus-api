namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class RetificacaoComVersaoIlegivelEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Retificação com forma recusada e sem anexos responde às recusas mesmo com a versão corrente ilegível")]
    public async Task Retificar_FormaRecusadaSemAnexosEVersaoIlegivel_RecusaSemGravar()
    {
        ProcessoPublicavelComAMarca processo = await PublicarAsync("Retificação com versão ilegível");
        await TornarVersaoIlegivelAsync(processo);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo.ProcessoId);
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo.ProcessoId);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Pedido(processo.ProcessoId, documento, (await processo.UltimaVersaoPublicadaAsync()).ETag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);

        await ApoioDasRecusasJuntasDosAtos.ExigirCausasAsync(resposta,
            ["uniplus.validacao.obrigatorio", "uniplus.validacao.obrigatorio"], "configuracao", "ato");
        (await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    [Fact(DisplayName = "Retificação com documento de outro processo e sem anexos responde à recusa mesmo com a versão corrente ilegível")]
    public async Task Retificar_DocumentoDeOutroProcessoSemAnexosEVersaoIlegivel_RecusaSemGravar()
    {
        ProcessoPublicavelComAMarca processo = await PublicarAsync("Retificação com documento de outro processo");
        JsonObject configuracao = await LerConfiguracaoAsync(processo);
        await TornarVersaoIlegivelAsync(processo);
        ProcessoPublicavelComAMarca outro = await ProcessoPublicavelComAMarca.SemearAsync(fixture, "Outro processo", 1);
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo.ProcessoId);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(outro.DocumentoId);
        corpo["configuracao"] = configuracao;
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processo.ProcessoId, corpo, (await processo.UltimaVersaoPublicadaAsync()).ETag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        await ApoioDasRecusasJuntasDosAtos.ExigirCausasAsync(resposta,
            ["uniplus.selecao.processo_seletivo.documento_nao_encontrado"], "documentoEditalId");
        (await EstadoGravadoDoProcesso.LerAsync(fixture.Factory, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    private async Task<ProcessoPublicavelComAMarca> PublicarAsync(string nome)
    {
        ProcessoPublicavelComAMarca processo = await ProcessoPublicavelComAMarca.SemearAsync(fixture, nome, 1);
        using HttpResponseMessage publicada = await processo.PublicarAsync();
        publicada.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicada.Content.ReadAsStringAsync());
        return processo;
    }

    private async Task<JsonObject> LerConfiguracaoAsync(ProcessoPublicavelComAMarca processo)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        etag.Should().Be((await processo.UltimaVersaoPublicadaAsync()).ETag);
        return configuracao;
    }

    private static async Task TornarVersaoIlegivelAsync(ProcessoPublicavelComAMarca processo)
    {
        await processo.SucederComORegistroForaDaFormaAsync(registro => registro["hashesEdital"]!["anexos"] = "sim");
        (await processo.VersoesPublicadasAsync()).Should().Be(2);
    }

    private static HttpRequestMessage Pedido(Guid processoId, Guid documento, string etag)
    {
        JsonObject corpo = new() { ["motivo"] = "Correção", ["numero"] = "001/2026-R1", ["documentoEditalId"] = documento };
        return EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processoId, corpo, etag, Guid.CreateVersion7().ToString("N"));
    }
}
