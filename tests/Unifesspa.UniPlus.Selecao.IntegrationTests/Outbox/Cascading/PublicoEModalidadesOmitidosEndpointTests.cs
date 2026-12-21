namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PublicacaoPeloEndpointDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PublicoEModalidadesOmitidosEndpointTests(CascadingFixture fixture)
{
    private const string ModalidadeObrigatoria = "uniplus.selecao.banca.modalidade_da_convocacao_obrigatoria";

    [Fact(DisplayName = "A etapa sem condição de público é recusada no campo omitido")]
    public async Task Etapa_SemCondicaoDoPublico_RecusaOCampo()
    {
        (Guid processoId, JsonArray etapas) = await PrepararEtapasAsync();
        etapas[0]!.AsObject().Remove("condicaoDoPublico").Should().BeTrue();

        using HttpResponseMessage resposta = await EnviarEtapasAsync(processoId, etapas);

        await ConferirRecusaAsync(resposta, "etapas[0].condicaoDoPublico", "uniplus.selecao.etapa.condicao_do_publico_obrigatoria");
    }

    [Fact(DisplayName = "A banca da etapa sem modalidades da convocação é recusada no campo omitido")]
    public async Task BancaDaEtapa_SemModalidadesDaConvocacao_RecusaOCampo()
    {
        (Guid processoId, JsonArray etapas) = await PrepararEtapasAsync();
        etapas[1]!["bancas"]![0]!.AsObject().Remove("modalidadesDaConvocacao").Should().BeTrue();

        using HttpResponseMessage resposta = await EnviarEtapasAsync(processoId, etapas);

        await ConferirRecusaAsync(resposta, "etapas[1].bancas[0].modalidadesDaConvocacao", ModalidadeObrigatoria);
    }

    [Fact(DisplayName = "A banca da fase sem modalidades da convocação é recusada no campo omitido")]
    public async Task BancaDaFase_SemModalidadesDaConvocacao_RecusaOCampo()
    {
        (Guid processoId, JsonArray fases) = await PrepararFasesAsync();
        fases[1]!["bancasRequeridas"]![0]!.AsObject().Remove("modalidadesDaConvocacao").Should().BeTrue();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarCronogramaComCorpoCruAsync(cliente, processoId, fases.ToJsonString());

        await ConferirRecusaAsync(resposta, "fases[1].bancasRequeridas[0].modalidadesDaConvocacao", ModalidadeObrigatoria);
    }

    private async Task<(Guid ProcessoId, JsonArray Etapas)> PrepararEtapasAsync()
    {
        (Guid processoId, _) = await SemearProcessoAsync(fixture.Factory, nameof(PublicoEModalidadesOmitidosEndpointTests));
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado
            .SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        JsonArray etapas = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.EtapasIniciais(catalogos.TipoBancaId))!.AsArray();
        foreach (JsonNode? etapa in etapas)
        {
            etapa!["faseCodigo"] = "RESULTADO_FINAL";
        }

        return (processoId, etapas);
    }

    private async Task<(Guid ProcessoId, JsonArray Fases)> PrepararFasesAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearTipoDeAtoResultadoPreliminarAsync(fixture.Factory);
        Guid processoId = await SemearProcessoEmRascunhoAsync(fixture.Factory, nameof(PublicoEModalidadesOmitidosEndpointTests), OrigemCandidatos.InscricaoPropria);
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado
            .SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        JsonArray fases = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.CronogramaDeFases(catalogos))!.AsArray();
        return (processoId, fases);
    }

    private async Task<HttpResponseMessage> EnviarEtapasAsync(Guid processoId, JsonArray etapas)
    {
        using HttpRequestMessage request = new(HttpMethod.Put, new Uri($"/api/selecao/processos-seletivos/{processoId}/etapas", UriKind.Relative))
        {
            Content = JsonContent.Create(etapas),
        };
        Autenticar(request);
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        using HttpClient cliente = fixture.Factory.CreateClient();
        return await cliente.SendAsync(request);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string campo, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        (string? Campo, string? Codigo)[] recusas = [.. problema.RootElement.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))];
        recusas.Should().Contain((campo, codigo));
    }
}
