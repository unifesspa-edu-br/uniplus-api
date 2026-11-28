namespace Unifesspa.UniPlus.Portal.IntegrationTests.Certames;

using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Infrastructure;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;
using Unifesspa.UniPlus.Portal.Infrastructure.Origens;

/// <summary>
/// A resposta que o endpoint entrega, conferida a partir do que Publicações devolve: o leitor real da origem
/// e o controller real, trocando só a rede.
/// </summary>
[Trait("Category", "Integration")]
[SuppressMessage(
    "Performance",
    "CA1515:Consider making public types internal",
    Justification = "xUnit IClassFixture<T> exige tipo de teste público.")]
public sealed class IdentidadeDoAssinanteNaRespostaTests : IClassFixture<PortalComOrigensSimuladasApiFactory>
{
    private const string Rota = "/api/portal/certames/medicina-2027";
    private const string TipoDeMidiaDoAto = "application/vnd.uniplus.ato-normativo.v1+json";
    private const string NomeDoAssinante = "Assinante Sintético da Silva Teste";
    private const string EmailDoAssinante = "assinante.sintetico@example.test";
    private const string DocumentoDoAssinante = "***.901.234-**";

    private static readonly Guid ProcessoId = Guid.Parse("0199a000-0000-7000-8000-000000000001");
    private static readonly Guid AtoId = Guid.Parse("0199a000-0000-7000-8000-00000000000a");
    private static readonly Uri EditalNoAcervo = new("https://acervo.example/editais/medicina-2027/edital.pdf");

    private readonly PortalComOrigensSimuladasApiFactory _factory;

    public IdentidadeDoAssinanteNaRespostaTests(PortalComOrigensSimuladasApiFactory factory)
    {
        _factory = factory;
    }

    [Fact(DisplayName = "A resposta traz exatamente os campos públicos do certame, do ato e dos documentos")]
    public async Task Resposta_AtoComDocumentos_TrazOsCamposPublicosPrevistos()
    {
        using JsonDocument corpo = await PedirAsync();

        JsonElement raiz = corpo.RootElement;
        Nomes(raiz).Should().BeEquivalentTo(
            "identificador", "nome", "numeroEdital", "situacao", "documentoEditalUrl", "dataDoAto", "linhaDoTempo", "aviso");
        JsonElement evento = raiz.GetProperty("linhaDoTempo").EnumerateArray().Single();
        Nomes(evento).Should().BeEquivalentTo(
            "id", "data", "titulo", "numero", "ano", "tipo", "descricao", "documentoUrl", "documentos");
        Nomes(evento.GetProperty("tipo")).Should().BeEquivalentTo("codigo", "nome");
        JsonElement documento = evento.GetProperty("documentos").EnumerateArray().Single();
        Nomes(documento).Should().BeEquivalentTo("papel", "nome", "tipoDeMidia", "tamanhoBytes", "url");
        ConferirValores(evento, documento);
    }

    [Fact(DisplayName = "A identidade do assinante, devolvida pela origem, não aparece em nenhum nível da resposta")]
    public async Task Resposta_OrigemDevolveOAssinante_NaoExpoeAIdentidade()
    {
        using JsonDocument corpo = await PedirAsync();

        string texto = corpo.RootElement.GetRawText();
        texto.Should().NotContain(NomeDoAssinante).And.NotContain(EmailDoAssinante).And.NotContain(DocumentoDoAssinante);
        texto.Should().NotContainEquivalentOf("assinante");
    }

    private static string[] Nomes(JsonElement objeto) => [.. objeto.EnumerateObject().Select(static p => p.Name)];

    private static void ConferirValores(JsonElement evento, JsonElement documento)
    {
        evento.GetProperty("id").GetGuid().Should().Be(AtoId);
        evento.GetProperty("numero").GetString().Should().Be("012/2026");
        evento.GetProperty("tipo").GetProperty("codigo").GetString().Should().Be("EDITAL_ABERTURA");
        documento.GetProperty("nome").GetString().Should().Be("edital.pdf");
        documento.GetProperty("url").GetString().Should().Be(EditalNoAcervo.ToString());
    }

    private async Task<JsonDocument> PedirAsync()
    {
        _factory.Contrato.Resposta = new ConsultaDoCertame.Encontrado(
            new CertameDaOrigem(ProcessoId, AtoId, "Medicina 2027", "012/2026", EditalNoAcervo,
                new Dictionary<Guid, IReadOnlyList<DocumentoDoEvento>>
                {
                    [AtoId] = [new DocumentoDoEvento(PapelDoDocumento.Principal, "edital.pdf", "application/pdf", 1200, EditalNoAcervo)],
                },
                SituacaoDaInscricao.UltimosDias));

        using WebApplicationFactory<Portal.API.PortalApiAssemblyMarker> comLeitorReal = _factory.WithWebHostBuilder(UsarOLeitorRealDePublicacoes);
        using HttpClient client = comLeitorReal.CreateClient();
        using HttpResponseMessage resposta = await client.GetAsync(new Uri(Rota, UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return await JsonDocument.ParseAsync(await resposta.Content.ReadAsStreamAsync());
    }

    private void UsarOLeitorRealDePublicacoes(IWebHostBuilder builder) =>
        builder.ConfigureTestServices(servicos =>
        {
            servicos.RemoveAll<IRegistroDeAtosDoCertame>();
            servicos.AddPortalOrigens(EnderecosDasOrigens());
            servicos.RemoveAll<IContratoPublicoDoCertame>();
            servicos.AddSingleton<IContratoPublicoDoCertame>(_factory.Contrato);
            servicos.ConfigureAll<HttpClientFactoryOptions>(opcoes =>
                opcoes.HttpMessageHandlerBuilderActions.Add(construtor => construtor.PrimaryHandler = new PublicacoesComAssinante()));
        });

    private static IConfiguration EnderecosDasOrigens() =>
        new ConfigurationBuilder().AddInMemoryCollection(
        [
            new($"{OrigensOptions.SectionName}:{nameof(OrigensOptions.SelecaoBaseUrl)}", "http://uniplus-api.integration-not-real:8080"),
            new($"{OrigensOptions.SectionName}:{nameof(OrigensOptions.PublicacoesBaseUrl)}", "http://uniplus-api.integration-not-real:8080"),
        ]).Build();

    private static string AtoComAssinanteNaOrigem() => $$"""
        [{
          "id": "{{AtoId}}", "orgao": "UNIFESSPA", "serie": "EDITAL", "ano": 2026, "numero": "012/2026",
          "tipoCodigo": "EDITAL_ABERTURA", "tipoNome": "Edital de abertura",
          "congelaConfiguracao": true, "dataDoAto": "2026-12-01", "motivoRetificacao": null,
          "assinante": "{{NomeDoAssinante}}", "assinanteEmail": "{{EmailDoAssinante}}",
          "assinanteDocumento": "{{DocumentoDoAssinante}}", "assinaturas": [{ "nome": "{{NomeDoAssinante}}" }]
        }]
        """;

    private sealed class PublicacoesComAssinante : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage resposta = new(HttpStatusCode.OK) { Content = new StringContent(AtoComAssinanteNaOrigem(), Encoding.UTF8) };
            resposta.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(TipoDeMidiaDoAto) { CharSet = "utf-8" };
            resposta.RequestMessage = request;
            return Task.FromResult(resposta);
        }
    }
}
