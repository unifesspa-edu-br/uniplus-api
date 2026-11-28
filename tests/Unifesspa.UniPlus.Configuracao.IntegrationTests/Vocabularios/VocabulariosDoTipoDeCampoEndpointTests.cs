namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Vocabularios;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Contrato HTTP do vocabulário dos tipos de campo do formulário: códigos na ordem de declaração do enum, sem exigir
/// autenticação e sem cache. O texto do rótulo vem do catálogo do enum e não é escrito aqui.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class VocabulariosDoTipoDeCampoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Rota = "/api/configuracao/vocabularios/tipos-campo";

    private sealed record Item(string Codigo, string Rotulo);

    [Fact(DisplayName = "GET /vocabularios/tipos-campo devolve os oito tipos de campo, na ordem do enum, sem exigir autenticação")]
    public async Task ListarTiposDeCampo_SemAutenticacao_DevolveCodigosNaOrdemDoEnum()
    {
        using HttpClient client = fixture.Factory.CreateDefaultClient();

        Item[] itens = await ApoioDosVocabularios.LerAsync<Item>(client, "tipos-campo", "tipo-campo");

        itens.Select(static item => item.Codigo).Should().Equal(
            "NUMERO", "SIM_OU_NAO", "ESCOLHA_UNICA", "ESCOLHA_MULTIPLA", "TEXTO", "DATA", "ENDERECO", "MUNICIPIO");
        itens.Should().AllSatisfy(static item =>
        {
            CatalogoDe<TipoDeCampo>.TentarObter(item.Codigo, out TipoDeCampo tipo).Should().BeTrue();
            item.Rotulo.Should().NotBeNullOrWhiteSpace().And.Be(CodigoComRotulo<TipoDeCampo>.De(tipo).Rotulo);
        });
    }

    [Fact(DisplayName = "Versão inexistente da vendor MIME do vocabulário dos tipos de campo recusa com 406")]
    public async Task ListarTiposDeCampo_VersaoDesconhecidaDaVendorMime_Recusa()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(Rota, UriKind.Relative));
        request.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/vnd.uniplus.tipo-campo.v9+json"));

        using HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }
}
