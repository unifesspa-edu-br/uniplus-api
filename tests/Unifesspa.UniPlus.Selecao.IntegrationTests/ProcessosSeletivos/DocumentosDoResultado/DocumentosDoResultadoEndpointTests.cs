namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.DocumentosDoResultado;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

/// <summary>O pedido e a consulta do documento do resultado pela rota, com o Postgres e a autorização reais.</summary>
[Trait("Category", "Integration")]
[Collection(CascadingCollection.Name)]
public sealed class DocumentosDoResultadoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string DaUnidadeDona = "nestor.documento.da.dona";
    private const string SemConcessao = "leandro.documento.sem.concessao";

    private readonly WebApplicationFactory<HostAssemblyMarker> _host = DocumentoPelaRotaDeTeste.CriarHost(fixture);

    public async Task InitializeAsync()
    {
        foreach (string conta in new[] { Marlene, DaUnidadeDona, SemConcessao })
            await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, conta);
    }

    public async Task DisposeAsync() => await _host.DisposeAsync();

    [Fact(DisplayName = "O primeiro pedido responde 202 com o endereço da consulta, sem dizer quem pediu nem de que dados o documento depende")]
    public async Task Pedir_SemDocumento_Responde202ComOEndereco()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);

        using HttpResponseMessage pedido = await rotas.PedirAsync();
        string endereco = pedido.Headers.Location!.ToString();
        JsonElement documento = await CorpoAsync(pedido, HttpStatusCode.Accepted);
        JsonElement consultado = await CorpoAsync(await ConsultarAsync(_host, endereco), HttpStatusCode.OK);

        consultado.GetProperty("id").GetGuid().Should().Be(documento.GetProperty("id").GetGuid());
        documento.EnumerateObject().Select(static campo => campo.Name).Should()
            .BeEquivalentTo("id", "calculoId", "situacao", "falha", "pedidoEm", "geradoEm", "contaPodeAbrirArquivos", "arquivos", "assinantes");
        documento.GetRawText().Should().NotContain(Marlene);
        (await rotas.GravadosAsync()).Should().Equal(documento.GetProperty("id").GetGuid());
    }

    [Fact(DisplayName = "Com os mesmos dados, o pedido devolve o mesmo documento: 202 em geração e 200 depois de pronto, com os arquivos em ordem")]
    public async Task Pedir_MesmosDados_DevolveOMesmo()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirSemGerarAsync();

        JsonElement emGeracao = await CorpoAsync(await rotas.PedirAsync(), HttpStatusCode.Accepted);
        await rotas.TerminarAsync(documentoId, SituacaoDoDocumentoDoResultado.Pronto);
        JsonElement pronto = await CorpoAsync(await rotas.PedirAsync(), HttpStatusCode.OK);

        Resumo(emGeracao).Should().Be((documentoId, "EM_GERACAO", null));
        Anexos(emGeracao).Should().BeEmpty();
        Resumo(pronto).Should().Be((documentoId, "PRONTO", null));
        Anexos(pronto).Should().Equal("CLASSIFICACAO", "CLASSIFICACAO", "LISTA_DE_ESPERA", "LISTA_DE_ESPERA");
        pronto.GetRawText().Should().NotContainAny(rotas.Inscricoes.Select(static id => id.ToString()));
        (await rotas.ObterAsync(documentoId)).GetRawText().Should().Be(pronto.GetRawText());
        (await rotas.GravadosAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "A repetição com a mesma chave devolve a resposta guardada, mesmo depois de a geração falhar, e não cria outro documento")]
    public async Task Pedir_MesmaChave_RepeteAResposta()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirSemGerarAsync();
        string chave = Guid.NewGuid().ToString();

        JsonElement primeira = await CorpoAsync(await rotas.PedirAsync(chave: chave), HttpStatusCode.Accepted);
        await rotas.TerminarAsync(documentoId, SituacaoDoDocumentoDoResultado.Falhou);
        using HttpResponseMessage segunda = await rotas.PedirAsync(chave: chave);

        segunda.Headers.Contains("Idempotency-Replayed").Should().BeTrue();
        segunda.Headers.Location!.ToString().Should().EndWith(documentoId.ToString());
        (await CorpoAsync(segunda, HttpStatusCode.Accepted)).GetRawText().Should().Be(primeira.GetRawText());
        (await rotas.GravadosAsync()).Should().ContainSingle();
    }

    [Theory(DisplayName = "Depois de uma falha ou de um descarte, o pedido cria outro documento, e o anterior continua como terminou")]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou, "FALHOU", "SERVICO_INDISPONIVEL")]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado, "DESCARTADO", null)]
    public async Task Pedir_DepoisDeFalhaOuDescarte_CriaOutro(SituacaoDoDocumentoDoResultado situacao, string codigo, string? falha)
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid terminado = await rotas.PedirETerminarAsync(situacao);

        JsonElement novo = await CorpoAsync(await rotas.PedirAsync(), HttpStatusCode.Accepted);

        novo.GetProperty("id").GetGuid().Should().NotBe(terminado);
        JsonElement anterior = await rotas.ObterAsync(terminado);
        Resumo(anterior).Should().Be((terminado, codigo, falha));
        Anexos(anterior).Should().BeEmpty();
    }

    [Fact(DisplayName = "A geração que passou do prazo aparece como falha por tempo esgotado, sem que a consulta grave nada nem seja guardada")]
    public async Task Obter_ForaDoPrazo_Falhou()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.GravarForaDoPrazoAsync();

        using HttpResponseMessage resposta = await rotas.ConsultarAsync(documentoId);

        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        Resumo(await CorpoAsync(resposta, HttpStatusCode.OK)).Should().Be((documentoId, "FALHOU", "TEMPO_ESGOTADO"));
        (await rotas.GravadosAsync()).Should().Equal(documentoId);
    }

    [Fact(DisplayName = "O documento pedido por outro item do edital responde como o que não existe")]
    public async Task Obter_DeOutroItem_NaoEncontrado()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);
        string outroItem = DocumentoPelaRotaDeTeste.RotaDoItem(rotas.ProcessoId, HostComCalculoDeTeste.Definitivo.Id);

        JsonElement recusa = await CorpoAsync(await ConsultarAsync(_host, $"{outroItem}/{documentoId}"), HttpStatusCode.NotFound);
        JsonElement inexistente = await CorpoAsync(await rotas.ConsultarAsync(Guid.CreateVersion7()), HttpStatusCode.NotFound);

        foreach (string campo in new[] { "code", "title", "detail" })
            recusa.GetProperty(campo).GetString().Should().Be(inexistente.GetProperty(campo).GetString(), campo);
    }

    [Fact(DisplayName = "Só a unidade da fase usa as três rotas: a dona do processo e quem não tem concessão recebem 404, e quem está inscrito, 403")]
    public async Task TresRotas_Acesso()
    {
        DocumentoPelaRotaDeTeste rotas = await DocumentoPelaRotaDeTeste.CriarAsync(fixture, _host);
        await DocumentoPelaRotaDeTeste.ConcederAsync(fixture, DaUnidadeDona, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid documentoId = await rotas.PedirETerminarAsync(SituacaoDoDocumentoDoResultado.Pronto);

        foreach (string conta in new[] { DaUnidadeDona, SemConcessao })
            (await StatusDasTresRotasAsync(rotas, documentoId, conta)).Should().AllBeEquivalentTo(HttpStatusCode.NotFound, conta);
        await rotas.InscreverAsync(Marlene);
        (await StatusDasTresRotasAsync(rotas, documentoId, Marlene)).Should().AllBeEquivalentTo(HttpStatusCode.Forbidden);
        (await rotas.GravadosAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "Sem autenticação, as três rotas respondem 401")]
    public async Task TresRotas_SemAutenticacao_401()
    {
        using HttpClient cliente = _host.CreateClient();
        string rota = $"/api/selecao/processos-seletivos/{Guid.CreateVersion7()}/produtos-previstos/{Guid.CreateVersion7()}/documentos-do-resultado";
        string documento = $"{rota}/{Guid.CreateVersion7()}";

        using HttpResponseMessage pedido = await cliente.PostAsync(new Uri(rota, UriKind.Relative), content: null);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri(documento, UriKind.Relative));
        using HttpResponseMessage acesso = await cliente.GetAsync(new Uri($"{documento}/arquivos/{Guid.CreateVersion7()}/acesso", UriKind.Relative));

        new[] { pedido.StatusCode, consulta.StatusCode, acesso.StatusCode }.Should().AllBeEquivalentTo(HttpStatusCode.Unauthorized);
    }

    private static async Task<HttpStatusCode[]> StatusDasTresRotasAsync(DocumentoPelaRotaDeTeste rotas, Guid documentoId, string conta)
    {
        using HttpResponseMessage pedido = await rotas.PedirAsync(conta);
        using HttpResponseMessage consulta = await rotas.ConsultarAsync(documentoId, conta);
        using HttpResponseMessage acesso = await rotas.AbrirAsync(documentoId, Guid.CreateVersion7(), conta);
        return [pedido.StatusCode, consulta.StatusCode, acesso.StatusCode];
    }

    private static (Guid Id, string? Situacao, string? Falha) Resumo(JsonElement documento) => (
        documento.GetProperty("id").GetGuid(),
        documento.GetProperty("situacao").GetProperty("codigo").GetString(),
        documento.GetProperty("falha") is { ValueKind: not JsonValueKind.Null } falha ? falha.GetProperty("codigo").GetString() : null);

    private static string?[] Anexos(JsonElement documento) =>
        [.. documento.GetProperty("arquivos").EnumerateArray().Select(static arquivo => arquivo.GetProperty("anexo").GetProperty("codigo").GetString())];
}
