namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using Outbox.Cascading;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDoDefinitivoComRecursoSobreNotaTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O definitivo é recusado enquanto a decisão favorável sobre a nota não foi processada")]
    public async Task Publicar_DecisaoFavoravelNaoProcessada_Recusa()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        (Guid preliminar, _) = await PrepararCalculoAsync(host, cenario);
        await RecursoSobreNotaParaPublicacao.DecidirAsync(fixture, host, cenario, preliminar, SentidoDoMotivo.Favoravel);

        await ExigirRecusaAsync(host, cenario, CalculoDaClassificacaoErrorCodes.CorrecaoDeRecursoPorAplicar);
    }

    [Fact(DisplayName = "O definitivo é recusado quando a nota corrigida ainda não foi recalculada")]
    public async Task Publicar_DecisaoFavoravelProcessadaSemNovoCalculo_Recusa()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        (Guid preliminar, _) = await PrepararCalculoAsync(host, cenario);
        DecisaoDeRecursoSobreNotaEvent decisao = await RecursoSobreNotaParaPublicacao.DecidirAsync(fixture, host, cenario, preliminar, SentidoDoMotivo.Favoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);

        await ExigirRecusaAsync(host, cenario, PublicacaoDoResultadoErrorCodes.CalculoDesatualizado);
    }

    [Fact(DisplayName = "O definitivo publica a nota corrigida após novo cálculo")]
    public async Task Publicar_DecisaoFavoravelProcessadaComNovoCalculo_Publica()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        (Guid preliminar, _) = await PrepararCalculoAsync(host, cenario);
        DecisaoDeRecursoSobreNotaEvent decisao = await RecursoSobreNotaParaPublicacao.DecidirAsync(fixture, host, cenario, preliminar, SentidoDoMotivo.Favoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);
        Guid calculo = await CalcularDefinitivoAsync(host, cenario);

        await ConferirPublicacaoAsync(host, cenario, calculo, decisao.JulgamentoId);
    }

    [Fact(DisplayName = "O recurso negado processado permite publicar o cálculo existente do definitivo")]
    public async Task Publicar_DecisaoDesfavoravelProcessada_MantemCalculoAtual()
    {
        Cenario cenario = await _apoio.PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        (Guid preliminar, Guid calculo) = await PrepararCalculoAsync(host, cenario);
        DecisaoDeRecursoSobreNotaEvent decisao = await RecursoSobreNotaParaPublicacao.DecidirAsync(fixture, host, cenario, preliminar, SentidoDoMotivo.Desfavoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);

        await ConferirPublicacaoAsync(host, cenario, calculo, decisao.JulgamentoId);
        (await _apoio.GravadosAsync(cenario)).Should().HaveCount(2);
    }

    private async Task<(Guid Preliminar, Guid Calculo)> PrepararCalculoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        await CorpoAsync(await PedirAsync(host, cenario), HttpStatusCode.Created);
        using HttpClient cliente = host.CreateClient();
        Guid documento = await DocumentoAsync(cenario);
        Guid preliminar = (await CorpoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, cenario.Processo.ProcessoId, HostComCalculoDeTeste.Resultado.Id, documento), HttpStatusCode.Created)).GetProperty("atoId").GetGuid();
        Guid calculo = await CalcularDefinitivoAsync(host, cenario);
        return (preliminar, calculo);
    }

    private static async Task<Guid> CalcularDefinitivoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario) =>
        (await CorpoAsync(await PedirAsync(host, cenario, item: HostComCalculoDeTeste.Definitivo.Id), HttpStatusCode.Created)).GetProperty("id").GetGuid();

    private async Task<HttpResponseMessage> PublicarAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        using HttpClient cliente = host.CreateClient();
        Guid documento = await DocumentoAsync(cenario);
        return await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cliente, cenario.Processo.ProcessoId, HostComCalculoDeTeste.Definitivo.Id, documento);
    }

    private Task<Guid> DocumentoAsync(Cenario cenario) => PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
        fixture.Factory, cenario.Processo.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");

    private async Task ExigirRecusaAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, string codigo)
    {
        int antes = await QuantidadeDeAtosAsync(cenario);
        JsonElement recusa = await CorpoAsync(await PublicarAsync(host, cenario), HttpStatusCode.UnprocessableEntity);
        string?[] codigos = recusa.TryGetProperty("errors", out JsonElement erros)
            ? [.. erros.EnumerateArray().Select(erro => erro.GetProperty("code").GetString())]
            : [recusa.GetProperty("code").GetString()];
        codigos.Should().Contain(codigo);
        (await QuantidadeDeAtosAsync(cenario)).Should().Be(antes);
    }

    private Task<int> QuantidadeDeAtosAsync(Cenario cenario) => _apoio.NoBancoAsync(db => db.AtosDoProcesso
        .CountAsync(ato => ato.ProcessoSeletivoId == cenario.Processo.ProcessoId && ato.ItemDoEdital != null));

    private async Task ConferirPublicacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, Guid calculo, Guid julgamento)
    {
        Guid ato = (await CorpoAsync(await PublicarAsync(host, cenario), HttpStatusCode.Created)).GetProperty("atoId").GetGuid();
        Guid publicado = await _apoio.NoBancoAsync(db => db.PublicacoesDoCalculo.Where(p => p.AtoDoProcessoId == ato)
            .Select(p => p.CalculoId).SingleAsync());
        publicado.Should().Be(calculo);
        (await _apoio.NoBancoAsync(db => db.Set<JulgamentoDoDefinitivo>().AnyAsync(j => j.AtoId == ato && j.JulgamentoId == julgamento)))
            .Should().BeTrue();
    }
}
