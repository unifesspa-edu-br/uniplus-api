namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class ManifestacaoDeInteresseDaFaseEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "leandro.viana";
    private readonly ApoioDoPrazoDaManifestacaoNoEndpoint _apoio = new(fixture);

    [Theory]
    [InlineData("UMA_VEZ", PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo)]
    [InlineData("CONFIRMA_A_CADA_CHAMADA", PermissaoSelecao.ManifestacoesDeInteresseConsultar)]
    [InlineData(null, PermissaoSelecao.ManifestacoesDeInteresseConsultar)]
    public async Task Consultar_DeclaracaoPublicada_DevolveCampo(string? codigo, PermissaoSelecao permissao)
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync(codigo);
        await _apoio.ConcederSoAsync(Conta, UnidadesDeTeste.Ceps.OrigemId, permissao);
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement campo = corpo.RootElement.GetProperty("manifestacaoDeInteresse");
        if (codigo is null) campo.ValueKind.Should().Be(JsonValueKind.Null);
        else campo.GetProperty("codigo").GetString().Should().Be(codigo);
    }

    [Fact]
    public async Task Consultar_PermissaoEmOutraUnidade_Recusa()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Conta, UnidadesDeTeste.Cga.OrigemId);
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Consultar_SemPermissao_Recusa()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederSoAsync(Conta, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.InscricoesConsultar);
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Consultar_FaseSemChamadas_Recusa()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync();
        await _apoio.ConcederAsync(Conta, UnidadesDeTeste.Cga.OrigemId);
        string rota = $"/api/selecao/processos-seletivos/{publicado.ProcessoId}/fases/{publicado.FaseSemChamadas}/manifestacao-de-interesse";
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Conta, rota);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("UMA_VEZ")]
    [InlineData("CONFIRMA_A_CADA_CHAMADA")]
    public async Task Consultar_ComPrazo_DevolveDeclaracao(string codigo)
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync(codigo);
        await _apoio.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        using HttpResponseMessage prazo = await _apoio.DefinirAsync(Conta, publicado.Rota(1), new { inicio = agora.AddDays(1), fim = agora.AddDays(5) });
        prazo.StatusCode.Should().Be(HttpStatusCode.NoContent, await prazo.Content.ReadAsStringAsync());
        using HttpResponseMessage resposta = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        corpo.RootElement.GetProperty("manifestacaoDeInteresse").GetProperty("codigo").GetString().Should().Be(codigo);
    }

    [Fact]
    public async Task Consultar_RetificacaoPublicadaIncluiManifestacao_DevolveDeclaracao()
    {
        ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado = await _apoio.PublicarAsync(null);
        await _apoio.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage antes = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        antes.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument corpoAntes = JsonDocument.Parse(await antes.Content.ReadAsStringAsync());
        corpoAntes.RootElement.GetProperty("manifestacaoDeInteresse").ValueKind.Should().Be(JsonValueKind.Null);
        await IncluirManifestacaoAsync(publicado.ProcessoId);
        using HttpResponseMessage depois = await _apoio.ConsultarAsync(Conta, Rota(publicado));
        depois.StatusCode.Should().Be(HttpStatusCode.OK, await depois.Content.ReadAsStringAsync());
        using JsonDocument corpoDepois = JsonDocument.Parse(await depois.Content.ReadAsStringAsync());
        corpoDepois.RootElement.GetProperty("manifestacaoDeInteresse").GetProperty("codigo").GetString().Should().Be("UMA_VEZ");
    }

    private async Task IncluirManifestacaoAsync(Guid processoId)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processoId);
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processoId);
        configuracao["manifestacaoDeInteresse"] = "UMA_VEZ";
        using HttpResponseMessage resposta = await RetificacaoDeProcessoPublicadoDeTeste.EnviarComAConfiguracaoAsync(cliente, processoId, documento, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static string Rota(ApoioDoPrazoDaManifestacaoNoEndpoint.Publicado publicado) =>
        $"/api/selecao/processos-seletivos/{publicado.ProcessoId}/fases/{publicado.FaseComChamadas}/manifestacao-de-interesse";
}
