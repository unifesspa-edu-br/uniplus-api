namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>
/// Contra o host real, a publicação do resultado leva o cálculo do item e não corre junto com o cálculo dele: quem chega depois espera pela
/// trava do processo e decide com o que a primeira operação gravou.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoComCalculoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string TravaDoProcesso = "selecao.processos_seletivos";

    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Depois do preliminar, um dado muda, a classificação do definitivo é calculada e publicada, e o preliminar mantém o cálculo dele")]
    public async Task Publicar_PreliminarEDefinitivo_CadaUmComOSeuCalculo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        using HttpClient cliente = host.CreateClient();
        await ExigirRecusaAsync(cliente, cenario, PublicacaoDoResultadoErrorCodes.CalculoAusente);

        Guid doPreliminar = await CalcularAsync(host, cenario);
        Guid preliminar = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        Guid doDefinitivo = await CalcularAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        Guid definitivo = await AtoAceitoAsync(await PublicarAsync(cliente, cenario, HostComCalculoDeTeste.Definitivo.Id));

        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(
            new Dictionary<Guid, Guid> { [preliminar] = doPreliminar, [definitivo] = doDefinitivo });
    }

    [Fact(DisplayName = "Quando um dado muda depois do cálculo, a publicação é recusada até a classificação ser calculada de novo")]
    public async Task Publicar_DadoMudouDepoisDoCalculo_ExigeCalcularDeNovo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        using HttpClient cliente = host.CreateClient();
        await CalcularAsync(host, cenario);
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");

        await ExigirRecusaAsync(cliente, cenario, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
        Guid novo = await CalcularAsync(host, cenario);
        Guid ato = await AtoAceitoAsync(await PublicarAsync(cliente, cenario));

        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = novo });
    }

    [Fact(DisplayName = "A publicação que esperou o cálculo publica o cálculo que ele gravou")]
    public async Task Publicar_DuranteOCalculo_PublicaOCalculoNovo()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using CalculoParadoDeTeste calculo = new(fixture);
        await using WebApplicationFactory<HostAssemblyMarker> host = EsperaPelaTravaNoHost.Derivar(HostComCalculoDeTeste.Criar(fixture, umaOpcao: true));
        using HttpClient cliente = host.CreateClient();

        await calculo.PedirAsync(cenario);
        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario);
        await SessaoEsperandoBloqueio.AguardarAsync(fixture.ConnectionString, TravaDoProcesso);

        Guid calculado = await CalculoAceitoAsync(await calculo.ConcluirAsync());
        Guid ato = await AtoAceitoAsync(await publicacao);
        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = calculado });
    }

    [Fact(DisplayName = "O cálculo pedido durante a publicação espera por ela e não muda o cálculo que o ato publicou")]
    public async Task Calcular_DuranteAPublicacao_NaoMudaOCalculoPublicado()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        RetencaoDaConfirmacaoDaPublicacaoDoItem retencao = new();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostQueSeguraAPublicacao(retencao);
        using HttpClient cliente = host.CreateClient();
        Guid publicado = await CalcularAsync(host, cenario);
        retencao.Armar(cenario.Processo.ProcessoId, ChaveDoPreliminar());

        Task<HttpResponseMessage> publicacao = PublicarAsync(cliente, cenario);
        Task<Guid> outroCalculo = await CalcularEnquantoPublicaAsync(host, cenario, retencao);

        Guid ato = await AtoAceitoAsync(await publicacao);
        (await outroCalculo).Should().NotBe(publicado);
        (await CalculosPorAtoAsync(cenario)).Should().BeEquivalentTo(new Dictionary<Guid, Guid> { [ato] = publicado });
    }

    private WebApplicationFactory<HostAssemblyMarker> HostQueSeguraAPublicacao(RetencaoDaConfirmacaoDaPublicacaoDoItem retencao) =>
        EsperaPelaTravaNoHost.Derivar(HostComCalculoDeTeste.Criar(fixture, umaOpcao: true)).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(retencao))));

    /// <summary>Com a publicação retida, muda um dado, pede outro cálculo e só solta a publicação quando ele espera por ela.</summary>
    /// <returns>O cálculo em andamento, dentro de outra tarefa para o chamador não esperar por ele.</returns>
    private async Task<Task<Guid>> CalcularEnquantoPublicaAsync(
        WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, RetencaoDaConfirmacaoDaPublicacaoDoItem retencao)
    {
        int quemSegura = await retencao.AguardarRetidaAsync();
        await _apoio.RenumerarAsync(cenario.Inscricoes[0], "UNI-99999999");
        Task<Guid> calculo = CalcularAsync(host, cenario);
        await SessaoEsperandoBloqueio.AguardarBloqueadaPorAsync(fixture.ConnectionString, quemSegura, TravaDoProcesso);
        retencao.Liberar();
        return calculo;
    }

    private static async Task<Guid> CalcularAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid? item = null) =>
        await CalculoAceitoAsync(await PedirAsync(host, cenario, item: item));

    private static async Task<Guid> CalculoAceitoAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Cenario cenario, Guid? item = null)
    {
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        return await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, cenario.Processo.ProcessoId, item ?? HostComCalculoDeTeste.Resultado.Id, documento);
    }

    private static async Task<Guid> AtoAceitoAsync(HttpResponseMessage resposta) =>
        (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("atoId").GetGuid();

    private async Task ExigirRecusaAsync(HttpClient cliente, Cenario cenario, string codigo)
    {
        JsonElement problema = await CorpoAsync(await PublicarAsync(cliente, cenario), HttpStatusCode.UnprocessableEntity);

        problema.GetRawText().Should().Contain(codigo);
        (await CalculosPorAtoAsync(cenario)).Should().BeEmpty();
    }

    private Task<Dictionary<Guid, Guid>> CalculosPorAtoAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.AsNoTracking()
        .Where(publicacao => publicacao.ProcessoSeletivoId == cenario.Processo.ProcessoId)
        .ToDictionaryAsync(static publicacao => publicacao.AtoDoProcessoId, static publicacao => publicacao.CalculoId));

    private static string ChaveDoPreliminar() =>
        IdentidadeDoItemDoEdital.Dos([HostComCalculoDeTeste.FaseDoResultado], [])[HostComCalculoDeTeste.Resultado.Id].Chave;
}
