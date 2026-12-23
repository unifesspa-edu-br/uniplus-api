namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.LeituraDosItensPelaUnidadeDaFaseEndpointTests;

/// <summary>
/// A leitura dos atos de ponta a ponta contra o host real: quem acompanha o processo na unidade dona recebe todos, quem
/// publica na unidade de uma fase recebe só os dela, e quem não alcança nada não distingue o que existe do que não existe.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class LeituraDosAtosPelaUnidadeDaFaseEndpointTests : IAsyncLifetime
{
    private const string NaDona = "leandro.viana";
    private const string NaFase = "betina.neves";
    private const string Inscrita = "caroline.lima";
    private const string Midia = "application/vnd.uniplus.ato-do-processo.v1+json";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string AtoNaoEncontrado = "uniplus.selecao.ato_do_processo.nao_encontrado";

    private static readonly string[] CamposDoAto =
    [
        "id", "tipoCodigo", "tipoNome", "numero", "dataDoAto", "publicadoEm", "assinante", "atoCorrigidoId", "motivoDaCorrecao", "cicloDoItem",
        "publicacaoSubstituidaId", "politicaDeDivulgacaoConfirmada", "documentoPrincipal", "anexos", "corrigidaPor", "substituidaPor",
    ];

    private readonly CascadingFixture _fixture;

    public LeituraDosAtosPelaUnidadeDaFaseEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    private IServiceProvider Servicos => _fixture.Factory.Services;

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { NaDona, NaFase, Inscrita })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Quem acompanha o processo na unidade dona recebe todos os atos, com os campos de sempre, e consulta cada um deles")]
    public async Task UnidadeDona_RecebeTodos()
    {
        (ProcessoComResultadosPreliminares processo, Guid doCeps, Guid daCga) = await ComUmAtoEmCadaFaseAsync(nameof(UnidadeDona_RecebeTodos));
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosAcompanhar);

        JsonObject[] atos = await AtosAsync(processo.Client, NaDona, processo.ProcessoId);

        atos.Should().HaveCount(3, "a abertura e o ato de cada fase").And.AllSatisfy(static ato => ato.Select(static c => c.Key).Should().BeEquivalentTo(CamposDoAto));
        atos.Select(Id).Take(2).Should().Equal(daCga, doCeps);
        foreach (JsonObject ato in atos)
        {
            using HttpResponseMessage resposta = await LerAsync(processo.Client, NaDona, Rota(processo.ProcessoId, Id(ato)), Midia);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
            JsonNode.DeepEquals(JsonNode.Parse(await resposta.Content.ReadAsStringAsync()), ato).Should().BeTrue();
        }
    }

    [Fact(DisplayName = "Quem só publica na unidade da habilitação recebe só os atos dela, com a errata, e nenhum registro de negativa")]
    public async Task UnidadeDaFase_RecebeSoOsAtosDela()
    {
        (ProcessoComResultadosPreliminares processo, _, Guid daCga) = await ComUmAtoEmCadaFaseAsync(nameof(UnidadeDaFase_RecebeSoOsAtosDela));
        Guid errata = await CorrigirAsync(processo, await ConvocacaoAsync(processo), daCga);
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        (await AtosAsync(processo.Client, NaFase, processo.ProcessoId)).Select(Id).Should().Equal(errata, daCga);
        using HttpResponseMessage resposta = await LerAsync(processo.Client, NaFase, Rota(processo.ProcessoId, errata), Midia);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        DecisoesDe(NaFase, processo.ProcessoId).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase alcançada sem nenhum ato publicado responde a lista vazia")]
    public async Task UnidadeDaFase_SemAtos_ListaVazia()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(_fixture, nameof(UnidadeDaFase_SemAtos_ListaVazia));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        (await AtosAsync(processo.Client, NaFase, processo.ProcessoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem não alcança fase alguma recebe na lista o mesmo 404 do processo inexistente, e as negativas ficam registradas")]
    public async Task SemAlcance_ListaComoADoProcessoInexistente()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(_fixture, nameof(SemAlcance_ListaComoADoProcessoInexistente));

        using HttpResponseMessage existente = await LerAsync(processo.Client, NaFase, Rota(processo.ProcessoId), Midia);
        using HttpResponseMessage inexistente = await LerAsync(processo.Client, NaFase, Rota(Guid.CreateVersion7()), Midia);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(existente, ProcessoNaoEncontrado, HttpStatusCode.NotFound);
        (await CorpoSemOQueVariaPorPedidoAsync(existente)).Should().Be(await CorpoSemOQueVariaPorPedidoAsync(inexistente));
        DecisoesDe(NaFase, processo.ProcessoId).Should().HaveCount(3, "a unidade dona e a de cada fase").And.OnlyContain(static r => !r.Permitido);
    }

    [Fact(DisplayName = "O ato de outra fase e o edital respondem igual ao ato e ao processo inexistentes, com a negativa registrada")]
    public async Task AtoNaoAlcancado_MesmaRecusaDoInexistente()
    {
        (ProcessoComResultadosPreliminares processo, Guid doCeps, _) = await ComUmAtoEmCadaFaseAsync(nameof(AtoNaoAlcancado_MesmaRecusaDoInexistente));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid edital = await PublicacaoPeloEndpointDeTeste.ObterAtoIdAsync(processo.Api, processo.ProcessoId);
        string recusa = await RecusaDoAtoInexistenteAsync(processo.Client, processo.ProcessoId);

        foreach (string rota in new[] { Rota(processo.ProcessoId, doCeps), Rota(processo.ProcessoId, edital), Rota(Guid.CreateVersion7(), doCeps) })
        {
            using HttpResponseMessage resposta = await LerAsync(processo.Client, NaFase, rota, Midia);
            (await CorpoSemOQueVariaPorPedidoAsync(resposta)).Should().Be(recusa);
        }

        DecisoesDe(NaFase, processo.ProcessoId).Should().HaveCount(4, "a dona nas três consultas e a da fase no ato dela").And.OnlyContain(static r => !r.Permitido);
    }

    [Fact(DisplayName = "Quem publica na unidade da fase e está inscrito no processo recebe 403 na lista e no ato da fase")]
    public async Task InscritaNoProcesso_403()
    {
        (ProcessoComResultadosPreliminares processo, _, Guid daCga) = await ComUmAtoEmCadaFaseAsync(nameof(InscritaNoProcesso_403));
        await ConcederAsync(Inscrita, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await AcessoAFaseDoProcessoEndpointTests.InscreverAsync(Servicos, processo.ProcessoId, await VersaoAsync(processo.ProcessoId), Inscrita);

        foreach (string rota in new[] { Rota(processo.ProcessoId), Rota(processo.ProcessoId, daCga) })
        {
            using HttpResponseMessage resposta = await LerAsync(processo.Client, Inscrita, rota, Midia);
            await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.auth.impedido_por_inscricao_no_processo", HttpStatusCode.Forbidden);
        }
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa da lista e a do ato respondem 503")]
    public async Task RegistroIndisponivel_503()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(_fixture, nameof(RegistroIndisponivel_503));
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();

        foreach (string rota in new[] { Rota(processo.ProcessoId), Rota(processo.ProcessoId, Guid.CreateVersion7()) })
        {
            using HttpResponseMessage resposta = await LerAsync(cliente, NaFase, rota, Midia);
            resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
        }
    }

    private static async Task<string> RecusaDoAtoInexistenteAsync(HttpClient cliente, Guid processoId)
    {
        using HttpResponseMessage resposta = await LerAsync(cliente, NaFase, Rota(processoId, Guid.CreateVersion7()), Midia);
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, AtoNaoEncontrado, HttpStatusCode.NotFound);

        return await CorpoSemOQueVariaPorPedidoAsync(resposta);
    }

    private async Task<(ProcessoComResultadosPreliminares Processo, Guid DoCeps, Guid DaCga)> ComUmAtoEmCadaFaseAsync(string nome)
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(_fixture, nome);
        Guid doCeps = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        Guid daCga = await processo.PublicarOItemAsync(await ConvocacaoAsync(processo));

        return (processo, doCeps, daCga);
    }

    private static async Task<Guid> ConvocacaoAsync(ProcessoComResultadosPreliminares processo) =>
        (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(processo.Client, processo.ProcessoId)).GetProperty("fases").EnumerateArray()
            .SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())
            .Single(static item => item.GetProperty("tipoCodigo").GetString() == TipoDaConvocacao).GetProperty("id").GetGuid();

    private static async Task<Guid> CorrigirAsync(ProcessoComResultadosPreliminares processo, Guid itemId, Guid atoId)
    {
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            processo.Client, processo.ProcessoId, itemId, await processo.DocumentoDoItemAsync(), new(AtoCorrigidoId: atoId, Motivo: "Data errada"));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, corpo);

        return JsonNode.Parse(corpo)!["atoId"]!.GetValue<Guid>();
    }

    private Task<Guid> ConcederAsync(string contaId, Guid unidade, PermissaoSelecao permissao) =>
        ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(Servicos, contaId, unidade, permissao.Codigo);

    private RegistroDecisaoAcesso[] DecisoesDe(string contaId, Guid processoId) =>
        [.. Servicos.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados.Where(r => r.AtorContaId == contaId && r.ProcessoId == processoId)];

    private async Task<Guid> UnidadeDonaAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos.AsNoTracking()
            .Where(p => p.Id == processoId).Select(p => p.UnidadeAdministradoraOrigemId).SingleAsync();
    }

    private async Task<Guid> VersaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).SingleAsync();
    }

    private static string Rota(Guid processoId, Guid? atoId = null) =>
        $"/api/selecao/processos-seletivos/{processoId}/atos{(atoId is { } id ? $"/{id}" : "")}";

    private static Guid Id(JsonObject ato) => ato["id"]!.GetValue<Guid>();

    private static async Task<JsonObject[]> AtosAsync(HttpClient cliente, string contaId, Guid processoId)
    {
        using HttpResponseMessage resposta = await LerAsync(cliente, contaId, Rota(processoId), Midia);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);

        return [.. JsonNode.Parse(corpo)!.AsArray().Select(static ato => ato!.AsObject())];
    }
}
