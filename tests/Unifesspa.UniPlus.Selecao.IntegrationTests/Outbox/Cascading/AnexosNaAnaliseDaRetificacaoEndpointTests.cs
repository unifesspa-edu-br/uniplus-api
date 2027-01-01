namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDasRecusasDoDocumentoEDoTipoNoEdital;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusasDosAnexosEDoPeriodoNoEditalEndpointTests;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A análise da retificação confere os anexos do edital quando o pedido traz o bloco <c>edital</c>: as formas do bloco,
/// o item nulo da lista e as mesmas recusas do envio, nos mesmos campos e na mesma ordem.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AnexosNaAnaliseDaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string Prefixo = "uniplus.selecao.anexo_do_edital.";
    private const string CodigoDaRepeticao = "uniplus.selecao.ato_do_processo.anexo_nome_repetido";
    private const string CodigoDoNomeInvalido = Prefixo + "nome_invalido";
    private const string CodigoDoNaoEncontrado = Prefixo + "nao_encontrado";
    private const string CodigoObrigatorio = "uniplus.validacao.obrigatorio";

    private static readonly (string? Nome, string? Tipo, string? Hash)[] SemAnexos = [];
    private static readonly (string? Nome, string? Tipo, string? Hash)[] AnexosGravados =
        [("Cronograma.docx", TiposDeMidiaDeArquivo.Docx, new string('b', 64)), ("Quadro de vagas.pdf", "application/pdf", new string('a', 64))];

    [Theory(DisplayName = "Análise aceita as formas do bloco edital sem recusar anexos")]
    [InlineData(0, null)]
    [InlineData(1, "null")]
    [InlineData(2, "{}")]
    [InlineData(3, """{"anexos":null}""")]
    [InlineData(4, """{"anexos":[]}""")]
    public async Task Analisar_FormasDoEdital_SemRecusas(int caso, string? editalJson)
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, $"{nameof(Analisar_FormasDoEdital_SemRecusas)}-{caso}");
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(CorpoDaAnalise(documento, editalJson));
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(resposta, HttpStatusCode.OK)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Análise aceita a lista nova de anexos, e o envio grava a mesma lista")]
    public async Task Analisar_ListaNovaValida_AceitaEEnvioGrava()
    {
        CascadingApiFactory api = fixture.Factory;
        (HttpClient client, Guid id, Guid documentoDaRetificacao) = await PublicadoAsync(fixture, nameof(Analisar_ListaNovaValida_AceitaEEnvioGrava));
        JsonArray anexos = await SemearAnexosAsync(api, id);
        (JsonObject vigente, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        await ConferirVersaoInalteradaAsync(client, api, id, vigente, etag);
        using HttpRequestMessage pedido = Pedido(id, vigente, etag);
        pedido.Content = JsonContent.Create(CorpoDaAnaliseComEdital(vigente, anexos));
        using HttpResponseMessage analise = await client.SendAsync(pedido);
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(analise, HttpStatusCode.OK)).Should().BeEmpty();
        await ConferirVersaoInalteradaAsync(client, api, id, vigente, etag);
        using HttpResponseMessage envio = await EnviarComOsAnexosAsync(client, id, documentoDaRetificacao, vigente, anexos);
        envio.StatusCode.Should().Be(HttpStatusCode.NoContent, await envio.Content.ReadAsStringAsync());
        await ConferirAtoAsync(client, id, 2, AnexosGravados);
    }

    [Fact(DisplayName = "Análise devolve as mesmas recusas do envio para nomes repetidos, na mesma ordem")]
    public async Task Analisar_NomesRepetidos_DevolveAsMesmasRecusasDoEnvio()
    {
        CascadingApiFactory api = fixture.Factory;
        (HttpClient client, Guid id, Guid documentoDaRetificacao) = await PublicadoAsync(fixture, nameof(Analisar_NomesRepetidos_DevolveAsMesmasRecusasDoEnvio));
        Guid primeiro = await SemearAnexoConfirmadoAsync(api, id, "quadro.pdf");
        Guid segundo = await SemearAnexoConfirmadoAsync(api, id, "cronograma.pdf");
        JsonArray anexos = Anexos((primeiro, "Quadro de vagas"), (segundo, "Quadro de vagas"));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(CorpoDaAnaliseComEdital(documento, anexos));
        using HttpResponseMessage analise = await client.SendAsync(pedido);
        using HttpResponseMessage envio = await EnviarComOsAnexosAsync(client, id, documentoDaRetificacao, documento, anexos);
        (string? Codigo, string? Campo)[] esperadas = [(CodigoDaRepeticao, "anexos[1].nome")];
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(analise, HttpStatusCode.OK)).Should().Equal(esperadas);
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(envio, HttpStatusCode.UnprocessableEntity)).Should().Equal(esperadas);
    }

    [Fact(DisplayName = "Análise devolve as mesmas recusas do envio para o documento de outro processo, na mesma ordem")]
    public async Task Analisar_DocumentoDeOutroProcesso_DevolveAsMesmasRecusasDoEnvio()
    {
        CascadingApiFactory api = fixture.Factory;
        (HttpClient client, Guid id, Guid documentoDaRetificacao) = await PublicadoAsync(fixture, nameof(Analisar_DocumentoDeOutroProcesso_DevolveAsMesmasRecusasDoEnvio));
        (Guid outroProcesso, _) = await SemearProcessoSemFaseDeColetaAsync(api, nameof(Analisar_DocumentoDeOutroProcesso_DevolveAsMesmasRecusasDoEnvio));
        Guid anexoDeOutro = await SemearAnexoConfirmadoAsync(api, outroProcesso, "quadro.pdf");
        JsonArray anexos = Anexos((anexoDeOutro, "Quadro de vagas"));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(CorpoDaAnaliseComEdital(documento, anexos));
        using HttpResponseMessage analise = await client.SendAsync(pedido);
        using HttpResponseMessage envio = await EnviarComOsAnexosAsync(client, id, documentoDaRetificacao, documento, anexos);
        (string? Codigo, string? Campo)[] esperadas = [(CodigoDoNaoEncontrado, "anexos[0].documentoId")];
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(analise, HttpStatusCode.OK)).Should().Equal(esperadas);
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(envio, HttpStatusCode.UnprocessableEntity)).Should().Equal(esperadas);
    }

    [Fact(DisplayName = "Análise com item nulo na lista de anexos responde 200 com as recusas do obrigatório e do nome inválido, nunca 500")]
    public async Task Analisar_ItemNuloNaLista_Retorna200ComAsRecusasFixadas()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_ItemNuloNaLista_Retorna200ComAsRecusasFixadas));
        (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        JsonArray anexos = JsonNode.Parse("[null]")!.AsArray();
        using HttpRequestMessage pedido = Pedido(id, documento, etag);
        pedido.Content = JsonContent.Create(CorpoDaAnaliseComEdital(documento, anexos));
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        (string? Codigo, string? Campo)[] esperadas = [(CodigoObrigatorio, "anexos[0].documentoId"), (CodigoDoNomeInvalido, "anexos[0].nome")];
        (await ComparacaoDaAnaliseDeTeste.RecusasAsync(resposta, HttpStatusCode.OK)).Should().Equal(esperadas);
    }

    private static JsonObject CorpoDaAnalise(JsonObject documento, string? editalJson)
    {
        JsonObject corpo = new() { ["configuracao"] = documento.DeepClone() };
        if (editalJson is not null)
        {
            corpo["edital"] = JsonNode.Parse(editalJson);
        }
        return corpo;
    }

    private static JsonObject CorpoDaAnaliseComEdital(JsonObject documento, JsonArray anexos) => new()
    {
        ["configuracao"] = documento.DeepClone(),
        ["edital"] = new JsonObject { ["anexos"] = anexos.DeepClone() },
    };

    private static JsonArray Anexos(params (Guid DocumentoId, string Nome)[] anexos) =>
        JsonSerializer.SerializeToNode(anexos.Select(static anexo => new { documentoId = anexo.DocumentoId, nome = anexo.Nome }))!.AsArray();

    private static Task<HttpResponseMessage> EnviarComOsAnexosAsync(HttpClient client, Guid processoId, Guid documentoDaRetificacao,
        JsonObject documento, JsonArray anexos)
    {
        JsonObject corpo = CorpoDa(documentoDaRetificacao);
        corpo["configuracao"] = documento.DeepClone();
        corpo["anexos"] = anexos.DeepClone();
        return EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(client, processoId, corpo);
    }

    private static async Task<JsonArray> SemearAnexosAsync(CascadingApiFactory api, Guid processoId)
    {
        DocumentoAPublicar quadro = CriarAnexo(processoId, "quadro.pdf", TiposDeMidiaDeArquivo.Pdf, 'a');
        DocumentoAPublicar cronograma = CriarAnexo(processoId, "cronograma.docx", TiposDeMidiaDeArquivo.Docx, 'b');
        await SalvarAsync(api, quadro, cronograma);
        // A lista pedida inverte a ordem da semeadura, para provar que o envio guarda a ordem do pedido.
        return Anexos((cronograma.Id, "Cronograma"), (quadro.Id, "Quadro de vagas"));
    }

    private static DocumentoAPublicar CriarAnexo(Guid processoId, string nomeArquivo, string tipoDeMidia, char hash)
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(processoId, finalidade: FinalidadeDoDocumento.AnexoDoEdital,
            nomeArquivo: nomeArquivo, tipoDeMidia: tipoDeMidia);
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string(hash, 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        return documento;
    }

    private static async Task SalvarAsync(CascadingApiFactory api, params DocumentoAPublicar[] documentos)
    {
        await using AsyncServiceScope escopo = api.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        db.DocumentosAPublicar.AddRange(documentos);
        await db.SaveChangesAsync();
    }

    private async Task ConferirVersaoInalteradaAsync(HttpClient client, CascadingApiFactory api, Guid processoId, JsonObject documento, string etag)
    {
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        etagAtual.Should().Be(etag);
        JsonNode.DeepEquals(atual, documento).Should().BeTrue("a análise não grava nada");
        (await ContarVersoesAsync(api, processoId)).Should().Be(1);
        await ConferirAtoAsync(client, processoId, 1, SemAnexos);
    }

    private async Task ConferirAtoAsync(HttpClient cliente, Guid processo, int numero, (string? Nome, string? Tipo, string? Hash)[] esperados)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid ato = await db.VersoesConfiguracao.AsNoTracking().Where(v => v.ProcessoSeletivoId == processo && v.NumeroVersao == numero).Select(v => v.AtoCriadorId).SingleAsync();
        using HttpRequestMessage pedido = new(HttpMethod.Get, $"/api/publicacoes/atos/{ato}");
        pedido.Headers.TryAddWithoutValidation("Accept", "application/vnd.uniplus.ato-normativo.v1+json");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("anexos").EnumerateArray().Select(a => (a.GetProperty("nome").GetString(), a.GetProperty("tipoMidia").GetString(), a.GetProperty("hash").GetString()))
            .Should().Equal(esperados);
    }
}
