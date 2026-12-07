namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class RemocaoConcorrenteComPublicacaoDoRascunhoTests(CascadingFixture fixture)
{
    private const string Pessoa = "pessoa.disputa.rascunho";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemoverEDepoisPublicar_RespeitaOrdemDaTravaDoRascunho(bool remocaoPrimeiro)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, cliente);
        await cenario.ConcederConfigurarEPublicarAsync(Pessoa, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Pessoa);
        (HttpResponseMessage remocao, HttpResponseMessage publicacao) = await DisputarAsync(cenario, rascunho, remocaoPrimeiro);
        using HttpResponseMessage respostaRemocao = remocao;
        using HttpResponseMessage respostaPublicacao = publicacao;
        await ConferirRespostasAsync(remocao, publicacao, remocaoPrimeiro);
        await ConferirEstadoAsync(cenario, rascunho, remocaoPrimeiro);
    }

    private async Task<(HttpResponseMessage, HttpResponseMessage)> DisputarAsync(
        CenarioDaPublicacaoDoRascunho cenario, CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho, bool remocaoPrimeiro)
    {
        await using SessaoQueRetemProcessoOuRascunho retida = await SessaoQueRetemProcessoOuRascunho.AbrirRascunhoAsync(fixture.ConnectionString, rascunho.Id);
        return await ApoioDaRemocaoDeDocumento.DisputarAsync(retida, fixture, remocaoPrimeiro,
            () => ApoioDaRemocaoDeDocumento.RemoverAsync(cenario.Cliente, Pessoa, rascunho.Id, rascunho.DocumentoDoEditalId),
            () => cenario.PublicarAsync(Pessoa, rascunho));
    }

    private static async Task ConferirRespostasAsync(HttpResponseMessage remocao, HttpResponseMessage publicacao, bool remocaoPrimeiro)
    {
        remocao.StatusCode.Should().Be(remocaoPrimeiro ? HttpStatusCode.NoContent : HttpStatusCode.UnprocessableEntity, await remocao.Content.ReadAsStringAsync());
        publicacao.StatusCode.Should().Be(remocaoPrimeiro ? HttpStatusCode.UnprocessableEntity : HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        string codigo = remocaoPrimeiro ? "uniplus.selecao.processo_seletivo.documento_nao_encontrado" : "uniplus.selecao.documento_a_publicar.publicado";
        (await (remocaoPrimeiro ? publicacao : remocao).Content.ReadAsStringAsync()).Should().Contain(codigo);
    }

    private async Task ConferirEstadoAsync(CenarioDaPublicacaoDoRascunho cenario,
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho, bool remocaoPrimeiro)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await db.DocumentosAPublicar.AsNoTracking().AnyAsync(d => d.Id == rascunho.DocumentoDoEditalId)).Should().Be(!remocaoPrimeiro);
        (await cenario.ContarAsync(rascunho.Id)).Should().Be(remocaoPrimeiro
            ? new CenarioDaPublicacaoDoRascunho.ContagemDaPublicacao(0, 0, 0, 0, 1)
            : new CenarioDaPublicacaoDoRascunho.ContagemDaPublicacao(1, 1, 1, 1, 0));
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() =>
        ClienteDoRascunhoDeTeste.HostComGeo(fixture, new FakeConferenciaEnderecoGeo().ComMunicipio("1504208", "PA", "Marabá"))
            .WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["TravaDoProcesso:EsperaMaxima"] = "00:00:30" })));
}
