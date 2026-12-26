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
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// Contra o host real, a publicação do resultado com o documento do resultado: as planilhas dele entram no ato e quem assina vem dele;
/// sem ele, a publicação segue o pedido.
/// </summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class PublicacaoComDocumentoDoResultadoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, DocumentoPelaRotaDeTeste.Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Com o documento pronto, o ato publica as planilhas e os nomes gravados nele, e o item não aceita nova geração")]
    public async Task Publicar_ComDocumento_DepoisNaoGera()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste documentos = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        Guid documentoId = await documentos.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);

        Guid atoId = await AtoAceitoAsync(await PublicarAsync(cliente, documentos.ProcessoId, documentoId));

        AtoDoProcesso ato = await AtoGravadoAsync(atoId);
        DocumentoDoResultado documento = await DocumentoGravadoAsync(documentoId);
        ato.Assinante.Should().Be(AssinantesDaEmissao.NomesNoAto(documento.AssinantesAptos()));
        ExigirPlanilhasNosAnexos(ato, PlanilhasDe(documento));
        (await AnexosNaPaginaPublicaAsync(cliente, documentos.ProcessoId, atoId)).Should().Equal(await SomasGravadasAsync(PlanilhasDe(documento)));
        (await ApoioDoCalculoPelaRota.CorpoAsync(await documentos.PedirAsync(), HttpStatusCode.Conflict)).GetRawText()
            .Should().Contain(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado);
    }

    [Fact(DisplayName = "Depois de uma nova geração, o documento anterior e o que está em geração são recusados, e o novo pronto é publicado")]
    public async Task Publicar_DepoisDeNovaGeracao_SoONovo()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste documentos = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        Guid anterior = await documentos.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        await documentos.RecalcularAsync();
        Guid novo = await documentos.PedirSemGerarAsync();

        await ExigirRecusaAsync(cliente, documentos.ProcessoId, anterior, PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
        await ExigirRecusaAsync(cliente, documentos.ProcessoId, novo, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
        await documentos.TerminarAsync(novo, SituacaoDoDocumentoDoResultado.Pronto);
        Guid atoId = await AtoAceitoAsync(await PublicarAsync(cliente, documentos.ProcessoId, novo));

        (await AtoGravadoAsync(atoId)).Anexos.Should().HaveCount(2);
    }

    [Fact(DisplayName = "Sem informar o documento, a publicação leva o assinante e os anexos do pedido, mesmo havendo documento pronto")]
    public async Task Publicar_SemInformarODocumento_SegueOPedido()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste documentos = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        await documentos.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid principal = await SemearPrincipalAsync(documentos.ProcessoId);

        Guid atoId = await AtoAceitoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, documentos.ProcessoId, HostComCalculoDeTeste.Resultado.Id, principal));

        AtoDoProcesso ato = await AtoGravadoAsync(atoId);
        ato.Assinante.Should().Be("Diretor do CEPS");
        ato.Anexos.Should().BeEmpty();
    }

    private static void ExigirPlanilhasNosAnexos(AtoDoProcesso ato, Guid[] planilhas) =>
        ato.Anexos.OrderBy(static anexo => anexo.Ordem).Select(static anexo => (anexo.DocumentoAPublicarId, anexo.NomeDeExibicao)).Should().Equal(
            (planilhas[0], "Resultado preliminar – Anexo I.ods"), (planilhas[1], "Resultado preliminar – Anexo II.ods"));

    private static Guid[] PlanilhasDe(DocumentoDoResultado documento)
    {
        ArquivoDoResultado[] planilhas = [.. documento.Arquivos.Where(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods)];
        return [.. new[] { AnexoDoResultado.Classificacao, AnexoDoResultado.ListaDeEspera }
            .Select(anexo => planilhas.Single(arquivo => arquivo.Anexo == anexo).DocumentoAPublicarId)];
    }

    // As somas que a página pública mostra, na ordem dela, depois do documento principal.
    private static async Task<string?[]> AnexosNaPaginaPublicaAsync(HttpClient cliente, Guid processoId, Guid atoId)
    {
        JsonElement[] documentos = [.. (await PublicarAtoAvulsoEndpointTests.AguardarNaPaginaPublicaAsync(cliente, processoId, atoId))
            .GetProperty("documentos").EnumerateArray()];
        documentos.Select(static documento => documento.GetProperty("papel").GetString()).Should().Equal("principal", "anexo", "anexo");
        return [.. documentos.Skip(1).Select(static documento => documento.GetProperty("hashSha256").GetString())];
    }

    private async Task<string?[]> SomasGravadasAsync(Guid[] arquivos)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        Dictionary<Guid, string?> somas = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosAPublicar.AsNoTracking()
            .Where(documento => arquivos.Contains(documento.Id)).ToDictionaryAsync(static documento => documento.Id, static documento => documento.HashSha256);
        somas.Values.Should().OnlyHaveUniqueItems().And.NotContainNulls();
        return [.. arquivos.Select(arquivo => somas[arquivo])];
    }

    [Fact(DisplayName = "O documento pronto de outro processo é recusado como não gerado")]
    public async Task Publicar_DocumentoDeOutroProcesso_Recusa()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste documentos = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        DocumentoPelaRotaDeTeste outro = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        Guid doOutro = await outro.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);

        await ExigirRecusaAsync(cliente, documentos.ProcessoId, doOutro, PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "A planilha gerada pelo sistema, citada nos anexos do pedido, é recusada")]
    public async Task Publicar_PlanilhaGeradaNosAnexos_Recusa()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = DocumentoPelaRotaDeTeste.CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        DocumentoPelaRotaDeTeste documentos = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, host);
        Guid documentoId = await documentos.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        Guid planilha = (await DocumentoGravadoAsync(documentoId)).Arquivos
            .First(static arquivo => arquivo.Formato == FormatoDeDocumento.Ods).DocumentoAPublicarId;

        using HttpResponseMessage resposta = await PublicarAsync(
            cliente, documentos.ProcessoId, documentoDoResultadoId: null, anexo: planilha, assinante: "Diretora Fictícia");

        (await ApoioDoCalculoPelaRota.CorpoAsync(resposta, HttpStatusCode.UnprocessableEntity)).GetRawText()
            .Should().Contain("uniplus.selecao.ato_do_processo.documento_nao_enviado_como_documento_de_ato");
    }

    private Task<Guid> SemearPrincipalAsync(Guid processoId) => PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(
        fixture.Factory, processoId, TiposDeMidiaDeArquivo.Pdf, "lista-ficticia.pdf");

    private async Task<HttpResponseMessage> PublicarAsync(
        HttpClient cliente, Guid processoId, Guid? documentoDoResultadoId, Guid? anexo = null, string? assinante = null)
    {
        Guid principal = await SemearPrincipalAsync(processoId);
        using HttpRequestMessage pedido = PublicarAtoAvulsoEndpointTests.Autenticado(HttpMethod.Post,
            $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos/{HostComCalculoDeTeste.Resultado.Id}/publicacoes");
        pedido.Content = CorpoDoPedido(principal, documentoDoResultadoId, anexo, assinante);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        return await cliente.SendAsync(pedido);
    }

    private static JsonContent CorpoDoPedido(Guid principal, Guid? documentoDoResultadoId, Guid? anexo, string? assinante) =>
        JsonContent.Create(new
        {
            numero = "7/2026",
            dataDoAto = PublicarAtoAvulsoEndpointTests.HojeEmTexto(),
            assinante,
            documentoPrincipalId = principal,
            anexos = anexo is { } id ? new[] { new { documentoId = id, nome = "Arquivo do resultado" } } : null,
            politicaDeDivulgacaoConfirmada = true,
            documentoDoResultadoId,
        });

    private static async Task<Guid> AtoAceitoAsync(HttpResponseMessage resposta) =>
        (await ApoioDoCalculoPelaRota.CorpoAsync(resposta, HttpStatusCode.Created)).GetProperty("atoId").GetGuid();

    private async Task ExigirRecusaAsync(HttpClient cliente, Guid processoId, Guid documentoId, string codigo) =>
        (await ApoioDoCalculoPelaRota.CorpoAsync(await PublicarAsync(cliente, processoId, documentoId), HttpStatusCode.UnprocessableEntity))
            .GetRawText().Should().Contain(codigo);

    private async Task<AtoDoProcesso> AtoGravadoAsync(Guid atoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().AtosDoProcesso.AsNoTracking()
            .Include(static ato => ato.Anexos).SingleAsync(ato => ato.Id == atoId);
    }

    private async Task<DocumentoDoResultado> DocumentoGravadoAsync(Guid documentoId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().DocumentosDoResultado.AsNoTracking()
            .Include(static documento => documento.Arquivos).Include(static documento => documento.Assinantes)
            .SingleAsync(documento => documento.Id == documentoId);
    }
}
