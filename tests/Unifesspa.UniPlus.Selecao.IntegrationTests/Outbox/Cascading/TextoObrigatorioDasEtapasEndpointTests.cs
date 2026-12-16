namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net.Http.Json;
using System.Text.Json.Nodes;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

/// <summary>
/// O <c>PUT /processos-seletivos/{id}/etapas</c> com o código do ato de um produto, o rótulo de um item de avaliação ou de um nível
/// de atendimento, ou o código e a versão da regra de prazo de um recurso, omitidos, nulos ou em branco: 422 no campo, na mesma
/// resposta das demais recusas da etapa, e nunca 400.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TextoObrigatorioDasEtapasEndpointTests(CascadingFixture fixture)
{
    private const string Obrigatorio = "uniplus.validacao.obrigatorio";
    private const string RotuloDoItem = "uniplus.selecao.item_de_avaliacao.rotulo_invalido";
    private const string PontuacaoDoItem = "uniplus.selecao.item_de_avaliacao.pontuacao_maxima_invalida";
    private const string RotuloDoNivel = "uniplus.selecao.nivel_de_atendimento.rotulo_invalido";
    private const string RegraDoRecurso = "uniplus.selecao.recurso_da_etapa.regra_catalogo_invalida";
    private static readonly Guid TipoProvaObjetiva = new("019fee1e-7000-7000-8000-000000000001");

    [Theory(DisplayName = "O código do ato do produto da etapa, omitido, nulo ou em branco, é recusado no campo do produto")]
    [InlineData("omitido")]
    [InlineData("nulo")]
    [InlineData("em branco")]
    public async Task Produto_SemCodigoDoAto_RecusaOCampo(string situacao)
    {
        JsonObject etapa = EtapaValida();
        JsonObject produto = new() { ["papel"] = "PRELIMINAR" };
        Declarar(produto, "atoCodigo", situacao);
        etapa["produtos"] = new JsonArray(produto);

        using HttpResponseMessage resposta = await PutEtapasAsync(etapa);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("etapas[0].produtos[0].atoCodigo", Obrigatorio));
    }

    [Theory(DisplayName = "O rótulo do item de avaliação, omitido, nulo ou em branco, é recusado no campo do item, junto da pontuação máxima zero")]
    [InlineData("omitido")]
    [InlineData("nulo")]
    [InlineData("em branco")]
    public async Task Item_SemRotulo_RecusaOCampoJuntoDaPontuacao(string situacao)
    {
        JsonObject etapa = EtapaValida();
        JsonObject item = new() { ["pontuacaoMaxima"] = 0 };
        Declarar(item, "rotulo", situacao);
        etapa["itensDeAvaliacao"] = new JsonArray(item);

        using HttpResponseMessage resposta = await PutEtapasAsync(etapa);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(
            resposta,
            ("etapas[0].itensDeAvaliacao[0].rotulo", RotuloDoItem),
            ("etapas[0].itensDeAvaliacao[0].pontuacaoMaxima", PontuacaoDoItem));
    }

    [Theory(DisplayName = "O rótulo do nível de atendimento, omitido, nulo ou em branco, é recusado no campo do nível")]
    [InlineData("omitido")]
    [InlineData("nulo")]
    [InlineData("em branco")]
    public async Task Nivel_SemRotulo_RecusaOCampo(string situacao)
    {
        JsonObject etapa = EtapaValida();
        JsonObject nivel = new() { ["fracao"] = 1 };
        Declarar(nivel, "rotulo", situacao);
        etapa["escalaDeAtendimento"] = new JsonArray(nivel);

        using HttpResponseMessage resposta = await PutEtapasAsync(etapa);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ("etapas[0].escalaDeAtendimento[0].rotulo", RotuloDoNivel));
    }

    [Theory(DisplayName = "O código ou a versão da regra de prazo do recurso, omitidos, nulos ou em branco, são recusados no campo, sem consultar o catálogo")]
    [InlineData("regraCodigo", "omitido")]
    [InlineData("regraCodigo", "nulo")]
    [InlineData("regraVersao", "omitido")]
    [InlineData("regraVersao", "em branco")]
    public async Task Recurso_SemRegra_RecusaOCampo(string campo, string situacao)
    {
        JsonObject etapa = EtapaValida();
        JsonObject recurso = RecursoValido();
        Declarar(recurso, campo, situacao);
        etapa["produtos"] = new JsonArray(new JsonObject { ["atoCodigo"] = CheckpointsDoEnvelopeFechado.CodigoAtoResultado, ["papel"] = "PRELIMINAR" });
        etapa["recursos"] = new JsonArray(recurso);

        using HttpResponseMessage resposta = await PutEtapasAsync(etapa);

        await RecusaDeCampoObrigatorioNoDominio.ConferirRecusasAsync(resposta, ($"etapas[0].recursos[0].{campo}", RegraDoRecurso));
    }

    private static void Declarar(JsonObject objeto, string campo, string situacao)
    {
        switch (situacao)
        {
            case "omitido":
                objeto.Remove(campo);
                break;
            case "nulo":
                objeto[campo] = null;
                break;
            default:
                objeto[campo] = "   ";
                break;
        }
    }

    private static JsonObject RecursoValido() => new()
    {
        ["regraCodigo"] = "RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO",
        ["regraVersao"] = "v1",
        ["prazoValor"] = 48,
        ["prazoUnidade"] = "HORAS",
        ["admiteInstanciaSuperior"] = false,
        ["efeitoSuspensivo"] = "SEM_EFEITO_SUSPENSIVO",
        ["quemPodeRecorrer"] = "TODOS_OS_PARTICIPANTES_DO_ATO",
        ["atoAncoraCodigo"] = CheckpointsDoEnvelopeFechado.CodigoAtoResultado,
    };

    private static JsonObject EtapaValida() => new()
    {
        ["nome"] = "Prova Objetiva",
        ["carater"] = CaraterEtapa.Classificatoria.Codigo(),
        ["tipoEtapaOrigemId"] = TipoProvaObjetiva,
        ["peso"] = 1,
        ["notaMaxima"] = 100,
        ["formaDeAvaliacao"] = "OBJETIVA",
        ["ordem"] = 1,
        ["faseCodigo"] = "RESULTADO_FINAL",
        ["condicaoDoPublico"] = System.Text.Json.JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.PublicoAmpla()),
        ["produtos"] = new JsonArray(),
        ["bancas"] = new JsonArray(),
        ["recursos"] = new JsonArray(),
    };

    private async Task<HttpResponseMessage> PutEtapasAsync(JsonObject etapa)
    {
        (Guid processoId, _) = await SemearProcessoAsync(fixture.Factory, nameof(TextoObrigatorioDasEtapasEndpointTests));
        using HttpRequestMessage request = new(
            HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processoId}/etapas", UriKind.Relative))
        {
            Content = JsonContent.Create(new JsonArray(etapa)),
        };
        Autenticar(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using HttpClient client = fixture.Factory.CreateClient();
        return await client.SendAsync(request);
    }
}
