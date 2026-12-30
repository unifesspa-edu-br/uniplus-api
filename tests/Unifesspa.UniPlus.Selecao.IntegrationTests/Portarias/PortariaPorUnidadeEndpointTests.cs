namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// Cada unidade cuida, na portaria, das análises que são dela: a das bancas da etapa é a unidade declarada para elas, e não a
/// da fase.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class PortariaPorUnidadeEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Listar_SemPermissao_RespondeIgualParaProcessoInexistente()
    {
        await using ProcessoComUnidadeDasBancas processo = await CriarComUnidadeDeclaradaAsync();
        await using PortariaNoHost host = new(fixture);
        string conta = await host.ContaNaUnidadeAsync(Guid.NewGuid());
        using HttpResponseMessage existente = await host.EnviarAsync(HttpMethod.Get, processo.ProcessoId, "portarias", conta);
        using HttpResponseMessage inexistente = await host.EnviarAsync(HttpMethod.Get, Guid.NewGuid(), "portarias", conta);

        existente.StatusCode.Should().Be(HttpStatusCode.NotFound).And.Be(inexistente.StatusCode);
        JsonNode.DeepEquals(await ProblemaAsync(existente), await ProblemaAsync(inexistente)).Should().BeTrue();
    }

    private static async Task<JsonObject> ProblemaAsync(HttpResponseMessage resposta)
    {
        JsonObject problema = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        problema.Remove("traceId");
        problema.Remove("instance");
        return problema;
    }

    [Fact(DisplayName = "A portaria das bancas da etapa é cuidada pela unidade declarada para elas, e não pela unidade só da fase")]
    public async Task Cuidar_ComUnidadeDeclarada_SoADeclarada()
    {
        await using ProcessoComUnidadeDasBancas processo = await CriarComUnidadeDeclaradaAsync();
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            processo.Contexto, processo.ProcessoId, "32/2026", processo.Heteroidentificacao.BancaId);
        Guid pessoa = (await PortariasNoBancoDeTeste.IncluirAsync(processo.Contexto, portaria.Id, new("emissor", "da-etapa"))).Id;
        await using PortariaNoHost host = new(fixture);
        string daFase = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        string daEtapa = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId);
        string caminho = $"portarias/{portaria.Id}";

        (await SituacaoAsync(host, HttpMethod.Get, processo, caminho, daFase)).Should().Be(HttpStatusCode.NotFound);
        (await SituacaoAsync(host, HttpMethod.Delete, processo, $"{caminho}/pessoas/{pessoa}", daFase)).Should().Be(HttpStatusCode.NotFound);
        (await PessoasVistasAsync(host, processo, portaria.Id, daEtapa)).Should().Equal(pessoa);
        (await SituacaoAsync(host, HttpMethod.Delete, processo, $"{caminho}/pessoas/{pessoa}", daEtapa)).Should().Be(HttpStatusCode.NoContent);
    }

    [Fact(DisplayName = "Numa portaria de duas unidades, uma não vê nem retira as pessoas da outra")]
    public async Task Cuidar_PortariaDeDuasUnidades_CadaUmaSoAsSuas()
    {
        await using ProcessoComUnidadeDasBancas processo = await CriarComUnidadeDeclaradaAsync();
        (Guid portaria, Guid daEtapa, Guid daFase) = await PortariaDasDuasUnidadesAsync(processo);
        await using PortariaNoHost host = new(fixture);
        string contaDaFase = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        string contaDaEtapa = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Cga.OrigemId);

        (await PessoasVistasAsync(host, processo, portaria, contaDaFase)).Should().Equal(daFase);
        (await PessoasVistasAsync(host, processo, portaria, contaDaEtapa)).Should().Equal(daEtapa);
        (await SituacaoAsync(host, HttpMethod.Delete, processo, $"portarias/{portaria}/pessoas/{daEtapa}", contaDaFase))
            .Should().Be(HttpStatusCode.NotFound);
        (await SituacaoAsync(host, HttpMethod.Delete, processo, $"portarias/{portaria}/pessoas/{daFase}", contaDaEtapa))
            .Should().Be(HttpStatusCode.NotFound);
        (await ApoioDaPortariaConcorrente.LerAsync(processo.Contexto, portaria)).Pessoas.Should().HaveCount(2)
            .And.OnlyContain(p => !p.Retirada);
    }

    private async Task<ProcessoComUnidadeDasBancas> CriarComUnidadeDeclaradaAsync()
    {
        ProcessoComUnidadeDasBancas processo = await ProcessoComUnidadeDasBancas.CriarAsync(fixture);
        await processo.DeclararUnidadeDasBancasAsync(UnidadesDeTeste.Cga);

        return processo;
    }

    private static async Task<(Guid Portaria, Guid DaEtapa, Guid DaFase)> PortariaDasDuasUnidadesAsync(ProcessoComUnidadeDasBancas processo)
    {
        Guid etapa = processo.Heteroidentificacao.BancaId;
        Guid fase = processo.BancaDaFase.BancaId;
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            processo.Contexto, processo.ProcessoId, "33/2026", etapa, fase);
        Guid daEtapa = (await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            processo.Contexto, portaria.Id, new("emissor", "da-etapa"), etapa)).Id;
        Guid daFase = (await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            processo.Contexto, portaria.Id, new("emissor", "da-fase"), fase)).Id;

        return (portaria.Id, daEtapa, daFase);
    }

    private static async Task<HttpStatusCode> SituacaoAsync(
        PortariaNoHost host, HttpMethod metodo, ProcessoComUnidadeDasBancas processo, string caminho, string conta)
    {
        using HttpResponseMessage resposta = await host.EnviarAsync(metodo, processo.ProcessoId, caminho, conta);

        return resposta.StatusCode;
    }

    private static async Task<Guid[]> PessoasVistasAsync(
        PortariaNoHost host, ProcessoComUnidadeDasBancas processo, Guid portaria, string conta)
    {
        string corpo = await host.ExigirAsync(HttpMethod.Get, processo.ProcessoId, $"portarias/{portaria}", conta);

        return [.. JsonNode.Parse(corpo)!["pessoas"]!.AsArray().Select(pessoa => pessoa!["id"]!.GetValue<Guid>())];
    }
}
