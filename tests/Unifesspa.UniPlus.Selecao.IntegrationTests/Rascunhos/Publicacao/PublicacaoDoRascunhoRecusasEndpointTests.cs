namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

/// <summary>
/// As recusas da publicação do rascunho que dependem do documento e dos cadastros: o 422 traz todas as causas pela posição enviada,
/// sem as pendências do checklist; o identificador legível em uso e o Geo fora do ar têm a resposta nomeada; em toda recusa nada é
/// gravado e o rascunho continua na mesma revisão.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PublicacaoDoRascunhoRecusasEndpointTests : IAsyncLifetime, IAsyncDisposable
{
    private const string Diogo = "diogo.souza";
    private const string IdentificadorEmUso = "uniplus.selecao.processo_seletivo.identificador_legivel_em_uso";
    private const string GeoIndisponivel = "uniplus.selecao.conferencia_endereco_geo.geo_indisponivel";

    private readonly CascadingFixture _fixture;
    private readonly CenarioDaPublicacaoDoRascunho _cenario;

    public PublicacaoDoRascunhoRecusasEndpointTests(CascadingFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        _fixture = fixture;
        _cenario = new CenarioDaPublicacaoDoRascunho(fixture);
    }

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Diogo, UnidadesDeTeste.Ceps.OrigemId);

    /// <summary>O cenário desta classe, para a conferência de que o fim de cada teste o descarta.</summary>
    internal CenarioDaPublicacaoDoRascunho Cenario => _cenario;

    /// <summary>Descarta o cenário e, com ele, o host que ele criou, para que as conexões dele com o banco fechem.</summary>
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();

    /// <summary>O mesmo descarte, para quem descarta a classe fora do xUnit; descartar duas vezes não tem efeito.</summary>
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact(DisplayName = "O documento sem nome e sem localidade responde 422 com as duas causas pela posição enviada, sem pendências, e o rascunho continua")]
    public async Task Publicar_DocumentoIncompleto_422ComTodasAsCausas()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo, SemNomeESemLocalidade);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement corpo = await Corpo(resposta);
        CamposDasCausas(corpo).Should().Contain(["/identificacao/nome", "/identificacao/localidadeCodigoIbge"]);
        corpo.TryGetProperty("pendencias", out _).Should().BeFalse();
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    [Fact(DisplayName = "A publicação recusa as opções inválidas gravadas pelo documento")]
    public async Task Publicar_OpcoesInvalidas_422ComRecusasNaOrdem()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo, ComOpcoesInvalidas);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Select(erro => Campo(erro, "code")).Should().ContainInOrder(
            "uniplus.selecao.edicoes_do_enem.ano_da_edicao_invalido",
            "uniplus.selecao.edicoes_do_enem.edicao_sem_leiaute",
            "uniplus.selecao.opcoes_do_dado.codigo_repetido",
            "uniplus.selecao.opcoes_do_dado.quantidade_maxima_maior_que_opcoes");
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    [Fact(DisplayName = "A máxima considera as opções distintas ao publicar")]
    public async Task Publicar_MaximaMaiorQueOpcoesDistintas_422()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo, ComMaximaAcimaDasOpcoes);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Select(erro => Campo(erro, "code")).Should().ContainInOrder(
            "uniplus.selecao.opcoes_do_dado.codigo_repetido", "uniplus.selecao.opcoes_do_dado.quantidade_maxima_maior_que_opcoes");
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    private static void ComMaximaAcimaDasOpcoes(JsonObject documento) => documento.ObterOuCriarObjeto("coleta")["opcoesDosDados"] = JsonNode.Parse("""
        [{"dadoCodigo":"EDICOES_DO_ENEM","opcoes":[{"codigo":"2024","rotulo":"2024"},
          {"codigo":"2024","rotulo":"2024"}],"quantidadeMaximaDeEscolhas":2}]
        """);

    private static void ComOpcoesInvalidas(JsonObject documento) => documento.ObterOuCriarObjeto("coleta")["opcoesDosDados"] = JsonNode.Parse("""
        [{"dadoCodigo":"EDICOES_DO_ENEM","opcoes":[{"codigo":"24","rotulo":"24"},
          {"codigo":"2023","rotulo":"2023"},{"codigo":"2023","rotulo":"2023"}],"quantidadeMaximaDeEscolhas":3}]
        """);

    [Fact(DisplayName = "A ordem de remanejamento antiga é recusada sem repetir a causa, e o rascunho continua")]
    public async Task Publicar_OrdemAntiga_422SemCausaRepetida()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(
            Diogo, ComOrdemDeRemanejamentoAntiga);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement[] erros = [.. (await Corpo(resposta)).GetProperty("errors").EnumerateArray()];
        erros.Should().ContainSingle(erro => Campo(erro, "field") == "/ordemDeRemanejamento"
            && Campo(erro, "code") == "uniplus.selecao.preenchimento_das_vagas.ordem_de_remanejamento_antiga_nao_aceita");
        erros.GroupBy(erro => (Campo(erro, "field"), Campo(erro, "code")))
            .Where(grupo => grupo.Count() > 1)
            .Select(grupo => grupo.Key)
            .Should().BeEmpty();
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    [Fact(DisplayName = "Trocar a unidade do documento por uma em que a pessoa não configura é recusado com 403, e o rascunho continua")]
    public async Task Substituir_UnidadeSemPermissao_403()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        JsonObject trocado = JsonNode.Parse(rascunho.Documento.ToJsonString())!.AsObject();
        trocado["identificacao"]!["unidadeAdministradoraCodigo"] = "CGA";

        using HttpResponseMessage resposta = await _cenario.Cliente.EnviarAsync(
            Diogo, HttpMethod.Put, $"{Rota}/{rascunho.Id}", trocado.ToJsonString(), "\"1\"", Guid.CreateVersion7().ToString());

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Corpo(resposta)).GetProperty("code").GetString().Should().Be("uniplus.selecao.rascunho_de_processo_seletivo.unidade_fora_da_permissao");
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    [Fact(DisplayName = "O identificador legível que outro processo já usa responde 409 nomeado, sem gravar, e o rascunho continua")]
    public async Task Publicar_IdentificadorEmUso_409()
    {
        RascunhoPronto primeiro = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        string identificador = primeiro.Documento["identificacao"]!["identificadorLegivel"]!.GetValue<string>();
        RascunhoPronto segundo = await _cenario.CriarRascunhoCompletoAsync(
            Diogo, documento => documento["identificacao"]!["identificadorLegivel"] = identificador);
        (await _cenario.PublicarAsync(Diogo, primeiro)).StatusCode.Should().Be(HttpStatusCode.Created);

        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Diogo, segundo);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Corpo(resposta)).GetProperty("code").GetString().Should().Be(IdentificadorEmUso);
        (await _cenario.ContarAsync(segundo.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
    }

    [Fact(DisplayName = "Com o Geo fora do ar a publicação responde 503, nada é gravado e o rascunho continua")]
    public async Task Publicar_GeoForaDoAr_503()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Diogo);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComGeo(_fixture, new FakeConferenciaEnderecoGeo().Indisponivel());
        await using CenarioDaPublicacaoDoRascunho comGeoForaDoAr = new(_fixture, new ClienteDoRascunhoDeTeste(_fixture) { HostComGeoSubstituido = host });

        using HttpResponseMessage resposta = await comGeoForaDoAr.PublicarAsync(Diogo, rascunho);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await Corpo(resposta)).GetProperty("code").GetString().Should().Be(GeoIndisponivel);
        await RascunhoDeveContinuarNaRevisao1Async(rascunho);
    }

    private static void ComOrdemDeRemanejamentoAntiga(JsonObject documento) =>
        documento["ordemDeRemanejamento"] = new JsonObject
        {
            ["regra"] = new JsonObject { ["codigo"] = "REMANEJAMENTO_ORDEM_LEI_12711", ["versao"] = "v1" },
            ["destinoFinalCodigo"] = "AC",
            ["destinos"] = new JsonArray(),
        };

    private static void SemNomeESemLocalidade(JsonObject documento)
    {
        JsonObject identificacao = documento["identificacao"]!.AsObject();
        identificacao.Remove("nome");
        identificacao.Remove("localidadeCodigoIbge");
    }

    private static string? Campo(JsonElement erro, string nome) =>
        erro.TryGetProperty(nome, out JsonElement valor) ? valor.GetString() : null;

    private static IEnumerable<string?> CamposDasCausas(JsonElement corpo) =>
        corpo.GetProperty("errors").EnumerateArray().Select(erro => erro.TryGetProperty("field", out JsonElement campo) ? campo.GetString() : null);

    private async Task RascunhoDeveContinuarNaRevisao1Async(RascunhoPronto rascunho)
    {
        (await _cenario.ContarAsync(rascunho.Id)).Should().Be(new ContagemDaPublicacao(0, 0, 0, 0, 1));
        using HttpResponseMessage lido = await _cenario.Cliente.EnviarAsync(Diogo, HttpMethod.Get, $"{Rota}/{rascunho.Id}");
        lido.Headers.ETag!.Tag.Should().Be("\"1\"");
    }
}
