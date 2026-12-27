namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDoDefinitivoComDocumentoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, DocumentoPelaRotaDeTeste.Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "O definitivo sem PDFs assinados recebe os mesmos códigos de recusa do preliminar e não cria ato")]
    public async Task Publicar_DefinitivoSemAssinados_RecusaComoOPreliminar()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        Guid preliminar = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        using HttpResponseMessage recusaPreliminar = await PublicarAsync(cliente, rotas.ProcessoId, HostComCalculoDeTeste.Resultado.Id, preliminar, []);
        await PublicarPreliminarAsync(cliente, rotas);
        await rotas.CalcularDefinitivoAsync();
        Guid definitivo = await DocumentoDefinitivoAsync(rotas);
        Guid[] atos = await AtosAsync(rotas.ProcessoId);

        using HttpResponseMessage recusa = await PublicarAsync(cliente, rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id, definitivo, []);

        await CompararRecusasAsync(recusaPreliminar, recusa);
        (await AtosAsync(rotas.ProcessoId)).Should().BeEquivalentTo(atos);
    }

    [Fact(DisplayName = "O definitivo é publicado com o último PDF assinado e confirmado de cada parte")]
    public async Task Publicar_DefinitivoComUltimosAssinados_Publica()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        await PublicarPreliminarAsync(cliente, rotas);
        Guid calculo = await rotas.CalcularDefinitivoAsync();
        Guid documento = await DocumentoDefinitivoAsync(rotas);
        Par[] assinados = await GravarAssinadosAsync(documento);

        JsonElement publicado = await ApoioDoCalculoPelaRota.CorpoAsync(
            await PublicarAsync(cliente, rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id, documento, assinados), HttpStatusCode.Created);

        await ConferirPublicacaoAsync(publicado.GetProperty("atoId").GetGuid(), calculo, assinados);
    }

    private static Task<Guid> DocumentoDefinitivoAsync(DocumentoPelaRotaDeTeste rotas) =>
        rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto, itemId: HostComCalculoDeTeste.Definitivo.Id);

    private async Task PublicarPreliminarAsync(HttpClient cliente, DocumentoPelaRotaDeTeste rotas)
    {
        Guid principal = await PrincipalAsync(rotas.ProcessoId);
        await ApoioDoCalculoPelaRota.CorpoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, rotas.ProcessoId, HostComCalculoDeTeste.Resultado.Id, principal), HttpStatusCode.Created);
    }

    private async Task<HttpResponseMessage> PublicarAsync(HttpClient cliente, Guid processoId, Guid itemId, Guid documentoId, Par[] assinados)
    {
        Guid principal = await PrincipalAsync(processoId);
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{itemId}/publicacoes");
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new
        {
            numero = "7/2026",
            dataDoAto = PublicarAtoAvulsoEndpointTests.HojeEmTexto(),
            documentoPrincipalId = principal,
            politicaDeDivulgacaoConfirmada = true,
            documentoDoResultadoId = documentoId,
            arquivosAssinados = assinados
        });
        return await cliente.SendAsync(pedido);
    }

    private Task<Guid> PrincipalAsync(Guid processoId) => PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
        fixture.Factory, processoId, TiposDeMidiaDeArquivo.Pdf, "ato-ficticio.pdf");

    private static string?[] Codigos(JsonElement resposta) => resposta.TryGetProperty("errors", out JsonElement erros)
        ? [resposta.GetProperty("code").GetString(), .. erros.EnumerateArray().Select(static erro => erro.GetProperty("code").GetString())]
        : [resposta.GetProperty("code").GetString()];

    private static async Task CompararRecusasAsync(HttpResponseMessage preliminar, HttpResponseMessage definitivo)
    {
        definitivo.StatusCode.Should().Be(preliminar.StatusCode).And.Be(HttpStatusCode.UnprocessableEntity);
        JsonElement respostaPreliminar = await preliminar.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement respostaDefinitivo = await definitivo.Content.ReadFromJsonAsync<JsonElement>();
        Codigos(respostaDefinitivo).Should().Equal(Codigos(respostaPreliminar)).And.Contain(PublicacaoDoResultadoErrorCodes.SemArquivoAssinado);
    }

    private async Task<Guid[]> AtosAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .Where(ato => ato.ProcessoSeletivoId == processoId).Select(static ato => ato.Id).ToArrayAsync();
    }

    private async Task<Par[]> GravarAssinadosAsync(Guid documentoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DocumentoDoResultado documento = await banco.DocumentosDoResultado.Include(item => item.Arquivos).SingleAsync(item => item.Id == documentoId);
        ArquivoDoResultado[] partes = [.. documento.Arquivos.Where(static item => item.Formato == FormatoDeDocumento.Pdf)];
        partes.Should().NotBeEmpty();
        List<Par> assinados = [];
        foreach (ArquivoDoResultado parte in partes)
            assinados.Add(await GravarUltimoAssinadoAsync(banco, parte));
        await banco.SaveChangesAsync();
        return [.. assinados];
    }

    private static async Task<Par> GravarUltimoAssinadoAsync(UniPlusDbContext banco, ArquivoDoResultado parte)
    {
        DocumentoAPublicar gerado = await banco.DocumentosAPublicar.SingleAsync(item => item.Id == parte.DocumentoAPublicarId);
        banco.Add(CriarAssinado(gerado, DateTimeOffset.UtcNow.AddMinutes(-1)));
        DocumentoAPublicar ultimo = CriarAssinado(gerado, DateTimeOffset.UtcNow);
        banco.Add(ultimo);
        return new(parte.Id, ultimo.Id);
    }

    private static DocumentoAPublicar CriarAssinado(DocumentoAPublicar gerado, DateTimeOffset confirmadoEm)
    {
        DocumentoAPublicar assinado = DocumentoAPublicar.IniciarAssinado(gerado, TimeProvider.System, TimeSpan.FromMinutes(15));
        assinado.EnviarParaVerificacao("etag-de-teste").IsSuccess.Should().BeTrue();
        assinado.RegistrarVerificado(2048, gerado.HashSha256!, confirmadoEm, assinado.ChaveDefinitivaPrevista, true).Should().BeTrue();
        return assinado;
    }

    private async Task ConferirPublicacaoAsync(Guid atoId, Guid calculo, Par[] assinados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid calculoPublicado = await banco.PublicacoesDoCalculo.Where(item => item.AtoDoProcessoId == atoId)
            .Select(static item => item.CalculoId).SingleAsync();
        Guid[] anexos = await banco.Set<AnexoDoAtoDoProcesso>().Where(item => item.AtoDoProcessoId == atoId)
            .Select(static item => item.DocumentoAPublicarId).ToArrayAsync();
        calculoPublicado.Should().Be(calculo);
        anexos.Should().Contain(assinados.Select(static par => par.AssinadoId));
    }

    private sealed record Par(Guid ArquivoId, Guid AssinadoId);
}
