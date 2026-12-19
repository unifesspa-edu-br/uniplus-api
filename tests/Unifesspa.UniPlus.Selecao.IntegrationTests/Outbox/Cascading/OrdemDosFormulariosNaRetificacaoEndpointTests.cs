namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class OrdemDosFormulariosNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "conta_ficticia_ordem_formularios";
    private const string AlteracaoNaoAceita = "uniplus.selecao.retificacao.alteracao_ainda_nao_aceita";

    [Fact]
    public async Task Retificar_InclusaoAoFim_PreservaAOrdemEAAnterior()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        Guid processo = await PublicarAsync(cenario);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await IncluirFormularioAsync(cliente, processo);

        Codigos(await ExportarAsync(cliente, processo)).Should().Equal("F_B", "RECURSO_RESULTADO", "F_C", "F_A");
        Codigos(await ExportarAsync(cliente, processo, "?versao=1")).Should().Equal("F_B", "RECURSO_RESULTADO", "F_C");
    }

    [Fact]
    public async Task Retificar_PrazoDepoisDaInclusao_MantemAOrdem()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        Guid processo = await PublicarAsync(cenario);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await IncluirFormularioAsync(cliente, processo);
        JsonObject documento = await ExportarAsync(cliente, processo);
        MudarOFimDaPrimeiraFase(documento, 1);
        using HttpResponseMessage resposta = await RetificarAsync(cliente, processo, documento, "002/2026-R2");

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        JsonObject exportado = await ExportarAsync(cliente, processo);
        Codigos(exportado).Should().Equal("F_B", "RECURSO_RESULTADO", "F_C", "F_A");
        FimDaPrimeiraFase(exportado).Should().Be(FimDaPrimeiraFase(documento));
    }

    [Fact]
    public async Task Retificar_FormulariosReordenados_RecusaSemCriarVersao()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        Guid processo = await PublicarAsync(cenario);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await IncluirFormularioAsync(cliente, processo);
        JsonObject documento = await ExportarAsync(cliente, processo);
        TrocarOsDoisPrimeiros(documento);
        int antes = await VersoesAsync(fixture, processo);
        using HttpResponseMessage resposta = await RetificarAsync(cliente, processo, documento, "002/2026-R2");

        (await ErrosDaRecusaAsync(resposta)).Should().Contain(e => e.Codigo == AlteracaoNaoAceita && e.Campo == "/formularios");
        (await VersoesAsync(fixture, processo)).Should().Be(antes);
    }

    private static async Task<Guid> PublicarAsync(CenarioDaPublicacaoDoRascunho cenario)
    {
        await cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, PrepararFormularios);
        using HttpResponseMessage resposta = await cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return rascunho.Id;
    }

    private static void PrepararFormularios(JsonObject documento)
    {
        foreach (JsonNode? fase in documento["cronograma"]!["fases"]!.AsArray())
        {
            ProjetarPrazo(fase!, "inicio", "fim");
        }
        JsonArray formularios = documento["formularios"]!.AsArray();
        JsonObject inscricao = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "INSCRICAO")!.AsObject();
        foreach (JsonNode? formulario in formularios)
        {
            ProjetarPrazo(formulario!, "inicioDoEnvio", "fimDoEnvio");
        }
        inscricao["codigo"] = "F_B";
        formularios.Add(FormularioFacultativo(inscricao, "F_C"));
    }

    private static void ProjetarPrazo(JsonNode parte, string inicio, string fim)
    {
        foreach (string campo in new[] { inicio, fim }.Where(campo => parte[campo] is not null))
        {
            parte[campo] = DateTimeOffset.Parse(parte[campo]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture).AddYears(20).ToUniversalTime()
                .ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    private static JsonObject FormularioFacultativo(JsonNode modelo, string codigo)
    {
        JsonObject formulario = modelo.DeepClone().AsObject();
        formulario.Remove("id");
        formulario["codigo"] = codigo;
        formulario["obrigatorio"] = false;
        formulario["itens"] = new JsonArray();
        formulario["grupos"] = new JsonArray();
        formulario["termos"] = new JsonArray();
        return formulario;
    }

    private async Task IncluirFormularioAsync(HttpClient cliente, Guid processo)
    {
        JsonObject documento = await ExportarAsync(cliente, processo);
        Codigos(documento).Should().Equal("F_B", "RECURSO_RESULTADO", "F_C");
        JsonNode modelo = documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "F_C")!;
        documento["formularios"]!.AsArray().Add(FormularioFacultativo(modelo, "F_A"));
        using HttpResponseMessage resposta = await RetificarAsync(cliente, processo, documento, "001/2026-R1");
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<HttpResponseMessage> RetificarAsync(HttpClient cliente, Guid processo, JsonObject documento, string numero)
    {
        Guid edital = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject corpo = CorpoDa(edital);
        corpo["numero"] = numero;
        corpo["configuracao"] = documento;
        return await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
    }

    private static void TrocarOsDoisPrimeiros(JsonObject documento)
    {
        JsonArray formularios = documento["formularios"]!.AsArray();
        JsonNode primeiro = formularios[0]!.DeepClone();
        formularios.RemoveAt(0);
        formularios.Insert(1, primeiro);
    }

    private static DateTimeOffset FimDaPrimeiraFase(JsonObject documento) =>
        DateTimeOffset.Parse(documento["cronograma"]!["fases"]![0]!["fim"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture);

    private static string[] Codigos(JsonObject documento) =>
        [.. documento["formularios"]!.AsArray().Select(static f => f!["codigo"]!.GetValue<string>())];

    private static async Task<JsonObject> ExportarAsync(HttpClient cliente, Guid processo, string consulta = "")
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao{consulta}", UriKind.Relative));
        ApoioDoCronogramaDeFasesPeloEndpoint.Autenticar(pedido);
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonNode.Parse(corpo)!.AsObject();
    }
}
