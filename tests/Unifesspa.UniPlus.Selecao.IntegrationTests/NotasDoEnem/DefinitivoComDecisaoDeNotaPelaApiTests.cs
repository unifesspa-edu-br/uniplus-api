namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
public sealed class DefinitivoComDecisaoDeNotaPelaApiTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O definitivo publica a nota corrigida e a decisão do recurso para a pessoa candidata")]
    public async Task Publicar_DecisaoDeNotaPelaApi_MostraDecisaoECalculoCorrigido()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> original = HostComCalculoDeTeste.Criar(
            fixture, umaOpcao: true, comBancaDaClassificacao: true, comRecurso: true);
        FakeTimeProvider relogio = new(DateTimeOffset.UtcNow);
        await using WebApplicationFactory<HostAssemblyMarker> host = original.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(relogio))));
        Guid preliminar = await PublicarPreliminarAsync(host, cenario);
        JulgamentoDeNotaParaPublicacao recurso = await JulgamentoDeNotaParaPublicacao.PrepararAsync(fixture, host, cenario, preliminar, relogio);
        (await ConsultarRecursoAsync(host, cenario, recurso)).GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        Guid decisao = await recurso.DecidirAsync(host);
        await AguardarProcessamentoAsync(decisao);
        await PublicarDefinitivoAsync(host, cenario);
        ConferirDecisao(await ConsultarRecursoAsync(host, cenario, recurso), recurso);
    }

    private async Task<Guid> PublicarPreliminarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        await _apoio.CalcularComPareceresAsync(host, cenario);
        return await PublicarAsync(host, cenario, HostComCalculoDeTeste.Resultado.Id);
    }

    private async Task PublicarDefinitivoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        Guid calculo = (await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created))
            .GetProperty("id").GetGuid();
        Guid definitivo = await PublicarAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        await ConferirCalculoAsync(cenario, calculo, definitivo);
    }

    private async Task<Guid> PublicarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid produto)
    {
        using HttpClient cliente = host.CreateClient();
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        return (await CorpoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, cenario.Processo.ProcessoId, produto, documento), HttpStatusCode.Created)).GetProperty("atoId").GetGuid();
    }

    private async Task AguardarProcessamentoAsync(Guid decisao)
    {
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(60));
        await EsperaPorCondicao.AguardarAsync(async _ => await _apoio.NoBancoAsync(db =>
            db.Set<DecisaoComNotaProcessada>().AnyAsync(item => item.DecisaoId == decisao)), prazo.Token, intervaloEmMilissegundos: 200);
    }

    private async Task ConferirCalculoAsync(Cenario cenario, Guid calculo, Guid definitivo)
    {
        Guid publicado = await _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.Where(p => p.AtoDoProcessoId == definitivo)
            .Select(p => p.CalculoId).SingleAsync());
        decimal? nota = await _apoio.NoBancoAsync(db => db.Set<ParticipacaoNoCalculo>()
            .Where(p => p.CalculoId == calculo && p.InscricaoId == cenario.Inscricoes[1]).Select(p => p.NotaFinal).SingleAsync());
        publicado.Should().Be(calculo);
        nota.Should().Be(900m);
    }

    private static async Task<JsonElement> ConsultarRecursoAsync(WebApplicationFactory<HostAssemblyMarker> host,
        Cenario cenario, JulgamentoDeNotaParaPublicacao recurso)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/inscricao/recursos/{recurso.Recurso.PrazoDeRecursoId}";
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, $"conta-{cenario.Inscricoes[1]:N}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.CpfHeader, Pessoas[1].Cpf);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.IssuerHeader, "https://issuer");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.recurso.v1+json");
        return await CorpoAsync(await cliente.SendAsync(pedido), HttpStatusCode.OK);
    }

    private static void ConferirDecisao(JsonElement consulta, JulgamentoDeNotaParaPublicacao recurso)
    {
        JsonElement decisao = consulta.GetProperty("decisoesPublicadas").EnumerateArray().Should().ContainSingle().Subject;
        decisao.GetProperty("decisao").GetRawText().Should().Be(consulta.GetProperty("decisoes")[0].GetRawText());
        decisao.GetProperty("resultado").GetProperty("codigo").GetString().Should().Be("DEFERIDO");
        decisao.GetProperty("motivo").GetProperty("codigo").GetString().Should().Be(recurso.Motivo.Codigo.Valor);
        decisao.GetProperty("justificativa").GetString().Should().Be("Justificativa fictícia.");
    }
}
