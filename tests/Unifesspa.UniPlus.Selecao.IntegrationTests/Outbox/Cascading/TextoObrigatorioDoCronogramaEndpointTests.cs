namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;

/// <summary>
/// O <c>PUT /processos-seletivos/{id}/cronograma-fases</c> com o código do ato de um produto da fase, ou o código e a versão da
/// regra de recurso e o código do ato que inicia o prazo, omitidos, nulos ou em branco: 422 no campo, com o código genérico de
/// campo obrigatório e um item por campo, e nunca 400.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class TextoObrigatorioDoCronogramaEndpointTests(CascadingFixture ambienteDeTeste)
{
    private const string RegraDeRecurso = "regraRecurso";

    [Theory(DisplayName = "O código do ato do produto da fase, omitido, nulo ou em branco, é recusado no campo do produto")]
    [InlineData("omitido")]
    [InlineData("nulo")]
    [InlineData("em branco")]
    public async Task Produto_SemCodigoDoAto_RecusaOCampo(string situacao)
    {
        (Guid processoId, JsonArray fases) = await PrepararAsync();
        Declarar(fases[1]!["produtos"]![0]!.AsObject(), "atoCodigo", situacao);

        await ConferirRecusaAsync(processoId, fases, "fases[1].produtos[0].atoCodigo");
    }

    [Theory(DisplayName = "O código, a versão ou o ato âncora da regra de recurso, omitidos, nulos ou em branco, são recusados no campo")]
    [InlineData("regraCodigo", "omitido")]
    [InlineData("regraCodigo", "nulo")]
    [InlineData("regraVersao", "em branco")]
    [InlineData("atoAncoraCodigo", "omitido")]
    [InlineData("atoAncoraCodigo", "nulo")]
    public async Task RegraDeRecurso_SemIdentificacao_RecusaOCampo(string campo, string situacao)
    {
        (Guid processoId, JsonArray fases) = await PrepararAsync();
        JsonObject regra = PayloadsDoEnvelopeFechado.RegraDeRecursoAncoradaNoResultado();
        Declarar(regra, campo, situacao);
        fases[1]![RegraDeRecurso] = regra;

        await ConferirRecusaAsync(processoId, fases, $"fases[1].regraRecurso.{campo}");
    }

    [Fact(DisplayName = "O ato do produto e as três identificações da regra de recurso omitidos são recusados na mesma resposta")]
    public async Task ProdutoERegraDeRecurso_Omitidos_RecusaTodosNaMesmaResposta()
    {
        (Guid processoId, JsonArray fases) = await PrepararAsync();
        fases[1]![RegraDeRecurso] = RegraDeRecursoSem("regraCodigo", "regraVersao", "atoAncoraCodigo");
        fases[1]!["produtos"]![0]!.AsObject().Remove("atoCodigo");

        await ConferirRecusaAsync(
            processoId,
            fases,
            "fases[1].produtos[0].atoCodigo",
            "fases[1].regraRecurso.regraCodigo",
            "fases[1].regraRecurso.regraVersao",
            "fases[1].regraRecurso.atoAncoraCodigo");
    }

    private static JsonObject RegraDeRecursoSem(params string[] campos)
    {
        JsonObject regra = PayloadsDoEnvelopeFechado.RegraDeRecursoAncoradaNoResultado();
        foreach (string campo in campos)
        {
            regra.Remove(campo);
        }

        return regra;
    }

    private static void Declarar(JsonObject objeto, string campo, string situacao)
    {
        switch (situacao)
        {
            case "omitido":
                objeto.Remove(campo).Should().BeTrue();
                break;
            case "nulo":
                objeto[campo] = null;
                break;
            default:
                objeto[campo] = "   ";
                break;
        }
    }

    private async Task ConferirRecusaAsync(Guid processoId, JsonArray fases, params string[] campos)
    {
        using HttpClient cliente = ambienteDeTeste.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarCronogramaComCorpoCruAsync(cliente, processoId, fases.ToJsonString());

        await RecusaDeObrigatorioDoDominio.ConferirAsync(resposta, campos);
    }

    private async Task<(Guid ProcessoId, JsonArray Fases)> PrepararAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearTipoDeAtoResultadoPreliminarAsync(ambienteDeTeste.Factory);
        Guid processoId = await SemearProcessoEmRascunhoAsync(
            ambienteDeTeste.Factory, nameof(TextoObrigatorioDoCronogramaEndpointTests), OrigemCandidatos.InscricaoPropria);
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado
            .SemearCatalogosRicosAsync(ambienteDeTeste.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        JsonArray fases = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.CronogramaDeFases(catalogos))!.AsArray();
        return (processoId, fases);
    }
}
