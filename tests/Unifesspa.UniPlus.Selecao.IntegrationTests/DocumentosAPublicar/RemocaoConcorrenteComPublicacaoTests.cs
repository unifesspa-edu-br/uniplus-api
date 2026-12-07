namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Globalization;
using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class RemocaoConcorrenteComPublicacaoTests(CascadingFixture fixture)
{
    [Fact]
    public Task Remover_AntesDoAtoAvulso_ImpedePublicacao() => ConferirConcorrenciaAsync(avulso: true, remocaoPrimeiro: true);

    [Fact]
    public Task PublicarAtoAvulso_AntesDaRemocao_ImpedeRemocao() => ConferirConcorrenciaAsync(avulso: true, remocaoPrimeiro: false);

    [Fact]
    public Task Remover_AntesDoEdital_ImpedePublicacao() => ConferirConcorrenciaAsync(avulso: false, remocaoPrimeiro: true);

    [Fact]
    public Task PublicarEdital_AntesDaRemocao_ImpedeRemocao() => ConferirConcorrenciaAsync(avulso: false, remocaoPrimeiro: false);

    private async Task ConferirConcorrenciaAsync(bool avulso, bool remocaoPrimeiro)
    {
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComEsperaLonga();
        using HttpClient cliente = host.CreateClient();
        (Guid processo, Guid documento) = await PrepararAsync(cliente, avulso);
        (HttpResponseMessage remocao, HttpResponseMessage publicacao) = await DisputarAsync(cliente, processo, documento, avulso, remocaoPrimeiro);
        using (remocao)
        using (publicacao)
        {
            await ConferirRespostasAsync(remocao, publicacao, avulso, remocaoPrimeiro);
            (await DocumentoExisteAsync(documento)).Should().Be(!remocaoPrimeiro);
            (await ContarAtosAsync(processo)).Should().Be((avulso ? 1 : 0) + (remocaoPrimeiro ? 0 : 1));
            if (!avulso && remocaoPrimeiro) (await ContarVersoesAsync(processo)).Should().Be(0);
        }
    }

    private async Task<(Guid Processo, Guid Documento)> PrepararAsync(HttpClient cliente, bool avulso)
    {
        if (!avulso)
            return await ApoioDaConcorrenciaDaPublicacao.PrepararEtapasAsync(fixture.Factory);
        (Guid processo, _) = await PublicarAtoAvulsoEndpointTests.PublicarEditalAsync(fixture.Factory, cliente);
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, processo, TiposDeMidiaDeArquivo.Pdf, "aviso.pdf");
        return (processo, documento);
    }

    private async Task<(HttpResponseMessage Remocao, HttpResponseMessage Publicacao)> DisputarAsync(
        HttpClient cliente, Guid processo, Guid documento, bool avulso, bool remocaoPrimeiro)
    {
        await using SessaoQueRetemProcessoOuRascunho retida = await SessaoQueRetemProcessoOuRascunho.AbrirAsync(fixture.ConnectionString, processo);
        return await ApoioDaRemocaoDeDocumento.DisputarAsync(retida, fixture, remocaoPrimeiro,
            () => ApoioDaRemocaoDeDocumento.RemoverAsync(cliente, processo, documento),
            () => PublicarAsync(cliente, processo, documento, avulso));
    }

    private static Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Guid processo, Guid documento, bool avulso) =>
        avulso ? PublicarAtoAvulsoEndpointTests.PublicarAvisoAsync(cliente, processo, documento)
            : PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo, documento);

    private static async Task ConferirRespostasAsync(HttpResponseMessage remocao, HttpResponseMessage publicacao, bool avulso, bool remocaoPrimeiro)
    {
        if (!remocaoPrimeiro)
        {
            publicacao.StatusCode.Should().Be(avulso ? HttpStatusCode.Created : HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
            await ConferirRecusaDaRemocaoAsync(remocao);
            return;
        }
        remocao.StatusCode.Should().Be(HttpStatusCode.NoContent, await remocao.Content.ReadAsStringAsync());
        publicacao.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await publicacao.Content.ReadAsStringAsync());
        (await publicacao.Content.ReadAsStringAsync()).Should().Contain(avulso ? "uniplus.selecao.ato_do_processo.documento_nao_encontrado" : "uniplus.selecao.processo_seletivo.documento_nao_encontrado");
    }

    private static async Task ConferirRecusaDaRemocaoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.documento_a_publicar.publicado");
    }

    private async Task<bool> DocumentoExisteAsync(Guid documento)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking().AnyAsync(d => d.Id == documento);
    }

    private async Task<int> ContarAtosAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .CountAsync(a => a.ProcessoSeletivoId == processo);
    }

    private async Task<int> ContarVersoesAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .CountAsync(v => v.ProcessoSeletivoId == processo);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComEsperaLonga() =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuracao) =>
            configuracao.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TravaDoProcesso:EsperaMaxima"] = TimeSpan.FromSeconds(30).ToString("c", CultureInfo.InvariantCulture),
            })));
}
