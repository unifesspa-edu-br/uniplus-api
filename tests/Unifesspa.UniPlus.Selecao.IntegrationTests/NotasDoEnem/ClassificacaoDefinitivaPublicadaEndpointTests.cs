namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Contracts;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>
/// Contra o host real, com a classificação calculada e os resultados publicados pela API, o que a chamada recebe como resultado definitivo.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class ClassificacaoDefinitivaPublicadaEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Só o ato do definitivo entrega quem ocupou vaga, e a correção dele passa a ser o ato, com o mesmo cálculo")]
    public async Task Ler_PreliminarDefinitivoECorrecao_SoODefinitivoVale()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await CalcularEPublicarOPreliminarAsync(host, cenario);
        DefinitivoPublicado soComOPreliminar = await LerAsync(host, cenario);

        Guid definitivo = await CalcularEPublicarAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);
        DefinitivoPublicado publicado = await LerAsync(host, cenario);
        Guid correcao = await PublicarAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id, new(AtoCorrigidoId: definitivo, Motivo: "Erro de digitação"));
        DefinitivoPublicado corrigido = await LerAsync(host, cenario);

        soComOPreliminar.Should().Be(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));
        ConferirPublicado(publicado, definitivo, cenario);
        corrigido.Classificacao.Should().BeEquivalentTo(publicado.Classificacao! with { AtoId = correcao });
    }

    [Fact(DisplayName = "Com o definitivo publicado, a leitura entrega as modalidades de quem participou do cálculo, e quem não participou não consta")]
    public async Task ModalidadesConcorridas_DefinitivoPublicado_DeQuemParticipou()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        await CalcularEPublicarOPreliminarAsync(host, cenario);
        await CalcularEPublicarAsync(host, cenario, HostComCalculoDeTeste.Definitivo.Id);

        IReadOnlyDictionary<Guid, IReadOnlyList<string>> modalidades = await NaLeituraAsync(host, leitura => leitura.ModalidadesConcorridasAsync(
            cenario.Processo.ProcessoId, cenario.Processo.OfertaTecnologicaId, [.. cenario.Inscricoes.Values, Guid.CreateVersion7()]));

        modalidades.Should().BeEquivalentTo(cenario.Inscricoes.Values.ToDictionary(static id => id, static IReadOnlyList<string> (_) => ["AC"]));
    }

    private static void ConferirPublicado(DefinitivoPublicado publicado, Guid ato, Cenario cenario)
    {
        publicado.Situacao.Should().Be(SituacaoDoDefinitivo.ComCalculo);
        ClassificacaoDefinitiva classificacao = publicado.Classificacao!;
        classificacao.AtoId.Should().Be(ato);
        classificacao.ClassificadosNasVagas.Select(static classificado => classificado.InscricaoId).Should().BeEquivalentTo(cenario.Inscricoes.Values);
        classificacao.ClassificadosNasVagas.Should().OnlyContain(classificado => classificado.OfertaCursoId == cenario.Processo.OfertaTecnologicaId);
    }

    private async Task CalcularEPublicarOPreliminarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        await _apoio.CalcularComPareceresAsync(host, cenario);
        await PublicarAsync(host, cenario, HostComCalculoDeTeste.Resultado.Id);
    }

    private async Task<Guid> CalcularEPublicarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid item)
    {
        await CorpoAsync(await PedirAsync(host, cenario, item: item), HttpStatusCode.Created);
        return await PublicarAsync(host, cenario, item);
    }

    private async Task<Guid> PublicarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid item,
        PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao? opcoes = null)
    {
        using HttpClient cliente = host.CreateClient();
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
            fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");
        HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId, item, documento, opcoes);
        return (await CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("atoId").GetGuid();
    }

    private static Task<DefinitivoPublicado> LerAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario) =>
        NaLeituraAsync(host, leitura => leitura.LerAsync(cenario.Processo.ProcessoId));

    private static async Task<T> NaLeituraAsync<T>(WebApplicationFactory<HostAssemblyMarker> host, Func<IClassificacaoDefinitivaPublicada, Task<T>> ler)
    {
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        return await ler(escopo.ServiceProvider.GetRequiredService<IClassificacaoDefinitivaPublicada>());
    }
}
