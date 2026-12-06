namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosDeDocumento;

using System.Net;
using System.Net.Http.Headers;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModelosPublicosEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Rota = "/api/configuracao/modelos-documento";
    private const string Midia = "application/vnd.uniplus.modelo-documento.v1+json";

    [Fact]
    public async Task Listar_Anonimo_RetornaListaESeloQuePermiteRevalidacao()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage primeira = CriarRequisicao(Midia);
        using HttpResponseMessage resposta = await client.SendAsync(primeira);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoCache.Should().BeTrue();
        resposta.Headers.ETag.Should().NotBeNull();
        using HttpRequestMessage segunda = CriarRequisicao(Midia);
        segunda.Headers.IfNoneMatch.Add(resposta.Headers.ETag!);
        using HttpResponseMessage revalidacao = await client.SendAsync(segunda);
        revalidacao.StatusCode.Should().Be(HttpStatusCode.NotModified);
    }

    [Fact]
    public async Task Listar_ComCopiaPendente_RetornaNoStoreSemSelo()
    {
        await using AsyncServiceScope scope = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = scope.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ModeloDeDocumento modelo = await CriarModeloPendenteAsync(scope, db);
        try
        {
            await ConferirRespostaComPendenciaAsync();
        }
        finally
        {
            modelo.Inativar();
            await db.SaveChangesAsync();
        }
    }

    private async Task ConferirRespostaComPendenciaAsync()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao(Midia);
        request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Headers.ETag.Should().BeNull();
    }

    private static async Task<ModeloDeDocumento> CriarModeloPendenteAsync(AsyncServiceScope scope, UniPlusDbContext db)
    {
        Guid tipoId = TipoDocumentoDeTeste.Criar(db).Id;
        ModeloDeDocumento modelo = ModeloDeDocumento.Cadastrar(new("Modelo pendente", null, tipoId)).Value!;
        TimeProvider relogio = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", relogio, TimeSpan.FromMinutes(1)).Value!;
        modelo.RegistrarConfirmacao(arquivo, 42, "hash", relogio);
        modelo.Ativar(relogio);
        db.ModelosDeDocumentoDoCadastro.Add(modelo);
        await db.SaveChangesAsync();
        return modelo;
    }

    [Fact]
    public async Task Listar_AnonimoComVersaoDesconhecida_Retorna406()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpRequestMessage request = CriarRequisicao("application/vnd.uniplus.modelo-documento.v9+json");
        using HttpResponseMessage resposta = await client.SendAsync(request);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    private static HttpRequestMessage CriarRequisicao(string midia)
    {
        HttpRequestMessage request = new(HttpMethod.Get, new Uri(Rota, UriKind.Relative));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(midia));
        return request;
    }
}
