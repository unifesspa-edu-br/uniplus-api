namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoFormularioPeloEndpoint;

/// <summary>
/// A leitura pública do formulário pelo código (UNI-REQ-0144), fim a fim pelo HTTP, sob
/// <c>/processos-seletivos/{id}/formularios/{codigo}</c> (ADR-0064).
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class FormulariosLeituraPublicaEndpointTests
{
    private readonly CascadingFixture _fixture;

    public FormulariosLeituraPublicaEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    [Fact(DisplayName = "GET público de processo em rascunho responde o MESMO que de processo inexistente")]
    public async Task Obter_ProcessoEmRascunho_RespondeIgualAoInexistente()
    {
        // A apresentação é anônima. Enquanto ela distinguia rascunho (422) de inexistente (404),
        // respondia a um estranho, numa requisição, se um identificador corresponde a um processo
        // que ainda não é público. Resolvendo pela divulgação, os dois deixam de ser distinguíveis
        // — nenhum dos dois tem linha.
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Obter_ProcessoEmRascunho_RespondeIgualAoInexistente));

        HttpResponseMessage emRascunho = await ctx.GetFormularioAsync();
        HttpResponseMessage inexistente = await ctx.Client.GetAsync(
            new Uri($"/api/selecao/processos-seletivos/{Guid.CreateVersion7()}/formularios/INSCRICAO", UriKind.Relative));

        emRascunho.StatusCode.Should().Be(HttpStatusCode.NotFound);
        emRascunho.StatusCode.Should().Be(
            inexistente.StatusCode, "a resposta não pode separar o que ainda não é público do que não existe");
    }

    [Fact(DisplayName = "GET público, sem autenticação, retorna 404 para processo inexistente")]
    public async Task Obter_ProcessoInexistente_404()
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Obter_ProcessoInexistente_404));

        HttpResponseMessage resposta = await ctx.Client.GetAsync(
            new Uri($"/api/selecao/processos-seletivos/{Guid.NewGuid()}/formularios/INSCRICAO", UriKind.Relative));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact(DisplayName = "GET público, sem autenticação, retorna 200 com título/termo/dados para processo publicado")]
    public async Task Obter_ProcessoPublicado_200ComFormularioEDados()
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Obter_ProcessoPublicado_200ComFormularioEDados));

        (await ctx.PutFormularioAsync("Formulário de Inscrição"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ctx.PutDadosAsync([])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ctx.PublicarEEsperarDivulgacaoAsync();

        HttpResponseMessage resposta = await ctx.GetFormularioAsync();

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        ConferirCabecalhoDoFormularioPublicado(doc.RootElement);
        ConferirCorRacaDoFormularioPublicado(doc.RootElement);
    }

    private static void ConferirCabecalhoDoFormularioPublicado(JsonElement raiz)
    {
        raiz.GetProperty("codigo").GetString().Should().Be(FormulariosDoProcessoDeTeste.Inscricao);
        raiz.GetProperty("obrigatorio").GetBoolean().Should().BeTrue();
        raiz.TryGetProperty("finalidade", out _).Should().BeFalse("o formulário se identifica só pelo código");
        JsonElement root = raiz.GetProperty("formulario");
        root.TryGetProperty("finalidade", out _).Should().BeFalse("o formulário se identifica só pelo código");
        root.GetProperty("titulo").GetString().Should().Be("Formulário de Inscrição");
        root.GetProperty("paginas").EnumerateArray().Select(static e => e.GetProperty("codigo").GetString())
            .Should().Equal(ConjuntoBasicoDaInscricao.CodigoDaSecao, "DADOS", "REVISAO");
        root.GetProperty("termos").GetArrayLength().Should().Be(0);
        JsonElement pressuposto = root.GetProperty("pressupostos").GetProperty("dados").EnumerateArray().Should().ContainSingle().Subject;
        pressuposto.GetProperty("dadoCodigo").GetString().Should().Be("IDADE_NA_DATA_DO_ENVIO");
        pressuposto.GetProperty("calculadoDe").EnumerateArray().Select(static d => d.GetString()).Should().Equal("DATA_NASCIMENTO");
    }

    private static void ConferirCorRacaDoFormularioPublicado(JsonElement raiz)
    {
        JsonElement root = raiz.GetProperty("formulario");
        JsonElement dados = root.GetProperty("coleta").GetProperty("itens");
        dados.GetArrayLength().Should().Be(ConjuntoBasicoDaInscricao.Itens.Count);
        JsonElement dado = dados.EnumerateArray().Single(static f => f.GetProperty("dadoCodigo").GetString() == "COR_RACA");
        dado.GetProperty("dadoCodigo").GetString().Should().Be("COR_RACA");
        JsonElement apresentacao = dado.GetProperty("apresentacao");
        apresentacao.GetProperty("rotulo").GetString().Should().Be("Cor ou raça");
        apresentacao.GetProperty("tipoDeCampo").GetProperty("codigo").GetString().Should().Be("ESCOLHA_UNICA");
        dado.GetProperty("paginaCodigo").GetString().Should().Be(ConjuntoBasicoDaInscricao.CodigoDaSecao);
        dado.TryGetProperty("obrigatoriedade", out _).Should().BeFalse("as regras do campo estão só nas regras do formulário");
        ConferirRegraDaCorRaca(root);
    }

    private static void ConferirRegraDaCorRaca(JsonElement root)
    {
        JsonElement regraDoCampo = root.GetProperty("regras").GetProperty("paginas").EnumerateArray()
            .SelectMany(static e => e.GetProperty("itens").EnumerateArray())
            .Single(static i => i.GetProperty("dadoCodigo").GetString() == "COR_RACA");
        regraDoCampo.GetProperty("regras").GetProperty("obrigatoriedade").GetProperty("tipo").GetString().Should().Be("SEMPRE");
        regraDoCampo.GetProperty("oferta").GetArrayLength().Should().BePositive("a resposta fora da oferta congelada não vale");
    }

    [Fact(DisplayName = "GET público lê cada formulário do processo publicado pelo próprio código, e o código que o processo não tem é 404")]
    public async Task Obter_DoisFormulariosPublicados_CadaUmPeloCodigo()
    {
        Contexto ctx = await PublicarComUmFormularioFacultativoAsync(nameof(Obter_DoisFormulariosPublicados_CadaUmPeloCodigo));

        HttpResponseMessage complementar = await ctx.GetFormularioAsync("DADOS_COMPLEMENTARES");
        HttpResponseMessage inexistente = await ctx.GetFormularioAsync("FORMULARIO_QUE_NAO_EXISTE");

        complementar.StatusCode.Should().Be(HttpStatusCode.OK, await complementar.Content.ReadAsStringAsync());
        using JsonDocument doc = JsonDocument.Parse(await complementar.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("codigo").GetString().Should().Be("DADOS_COMPLEMENTARES");
        doc.RootElement.GetProperty("obrigatorio").GetBoolean().Should().BeFalse();
        doc.RootElement.GetProperty("formulario").GetProperty("titulo").GetString().Should().Be("Dados complementares");
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<Contexto> PublicarComUmFormularioFacultativoAsync(string cenario)
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, cenario);
        Guid fase = await ctx.FaseDeInscricaoAsync();
        (await ctx.PutFormularioAsync("Formulário de Inscrição")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ctx.PutDadosAsync([])).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ctx.PutFormularioAsync("Dados complementares", codigo: "DADOS_COMPLEMENTARES", faseId: fase, obrigatorio: false))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        await ctx.PublicarEEsperarDivulgacaoAsync();
        return ctx;
    }

    /// <summary>
    /// O 404 anterior à divulgação é transitório: o mesmo endereço passa a servir o formulário assim que a materialização
    /// chega. Sem diretiva, um cache compartilhado atribui frescor heurístico à recusa e segue escondendo o formulário já público.
    /// </summary>
    [Fact(DisplayName = "GET público exige revalidação, inclusive na recusa anterior à divulgação")]
    public async Task Obter_AntesEDepoisDaDivulgacao_ExigeRevalidacao()
    {
        Contexto ctx = await SemearRascunhoAsync(_fixture, nameof(Obter_AntesEDepoisDaDivulgacao_ExigeRevalidacao));
        (await ctx.PutFormularioAsync("Formulário de Inscrição")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        HttpResponseMessage recusa = await ctx.GetFormularioAsync();
        recusa.StatusCode.Should().Be(HttpStatusCode.NotFound);
        ExigeRevalidacao(recusa, "a recusa é transitória e o endereço passa a servir o formulário quando a divulgação chega");

        await ctx.PublicarEEsperarDivulgacaoAsync();
        HttpResponseMessage servido = await ctx.GetFormularioAsync();
        servido.StatusCode.Should().Be(HttpStatusCode.OK);
        ExigeRevalidacao(servido, "o endereço também não muda quando uma retificação troca a versão servida");
    }

    private static void ExigeRevalidacao(HttpResponseMessage resposta, string motivo) =>
        resposta.Headers.CacheControl!.NoCache.Should().BeTrue(motivo);
}
