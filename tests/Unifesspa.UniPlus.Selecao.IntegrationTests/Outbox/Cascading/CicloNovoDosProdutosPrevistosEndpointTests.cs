namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDaRetificacaoComCiclosNovos;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;

/// <summary>Verifica a identificação de ciclo novo entre a consulta e a retificação.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloNovoDosProdutosPrevistosEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A retificação aceita o ciclo novo devolvido para o preliminar publicado")]
    public async Task Retificar_CicloDevolvidoPelaConsulta_AceitaDeclaracao()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Retificar_CicloDevolvidoPelaConsulta_AceitaDeclaracao));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        JsonElement ciclo = await CicloDaFaseAsync(processo);
        ciclo.ValueKind.Should().Be(JsonValueKind.Object);
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, 0)).Declarando(JsonNode.Parse(ciclo.GetRawText()));
        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "Após a publicação do definitivo, a consulta omite o ciclo e a retificação o recusa")]
    public async Task Retificar_DefinitivoPublicado_ConsultaDevolveNuloERecusaDeclaracao()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Retificar_DefinitivoPublicado_ConsultaDevolveNuloERecusaDeclaracao));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        JsonNode ciclo = JsonNode.Parse((await CicloDaFaseAsync(processo)).GetRawText())!;
        await processo.PublicarDepoisDosPrazosDeRecursoAsync(processo.Itens.DefinitivoDaFase);
        (await CicloDaFaseAsync(processo)).ValueKind.Should().Be(JsonValueKind.Null);
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, 0)).Declarando(ciclo);
        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        CausaLida causa = (await DeAsync(resposta)).Causas.Should().ContainSingle().Which;
        causa.Codigo.Should().Be(CicloNovoSemPreliminarAberto);
        causa.Campo.Should().Be("ciclosNovos[0]");
    }

    private static async Task<JsonElement> CicloDaFaseAsync(ProcessoComResultadosPreliminares processo) =>
        (await PublicarProdutoDoEditalEndpointTests.ItemAsync(processo.Client, processo.ProcessoId, processo.Itens.PreliminarDaFase))
            .GetProperty("cicloNovoNaRetificacao").Clone();
}
