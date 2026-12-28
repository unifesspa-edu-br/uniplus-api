namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A leitura dos itens previstos de ponta a ponta contra o host real: quem acompanha o processo na unidade dona recebe todas
/// as fases, quem publica na unidade de uma fase recebe só a dela, e quem não alcança nada não distingue o processo que
/// existe do que não existe. No processo de teste a fase de resultado é do CEPS e a de habilitação, da CGA.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class LeituraDosItensPelaUnidadeDaFaseEndpointTests : IAsyncLifetime
{
    private const string NaDona = "leandro.viana";
    private const string NaFase = "betina.neves";
    private const string Inscrita = "caroline.lima";
    private const string FaseDaCga = "HABILITACAO";
    internal const string TipoDaConvocacao = "CONVOCACAO";
    private const string MidiaDosItens = "application/vnd.uniplus.produtos-previstos-do-processo.v1+json";
    private const string MidiaDaPublicacao = "application/vnd.uniplus.publicacao-prevista-do-processo.v1+json";

    private readonly CascadingFixture _fixture;

    public LeituraDosItensPelaUnidadeDaFaseEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    private IServiceProvider Servicos => _fixture.Factory.Services;

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { NaDona, NaFase, Inscrita })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Quem acompanha o processo na unidade dona recebe todas as fases e itens, com os campos de sempre e os dois novos da fase")]
    public async Task UnidadeDona_RecebeTudo()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(UnidadeDona_RecebeTudo));
        await ConcederAsync(NaDona, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosAcompanhar);

        JsonObject resposta = await ItensAsync(processo.Client, NaDona, processo.ProcessoId);

        Campos(resposta).Should().BeEquivalentTo("nomeDoProcesso", "numeroDaVersao", "politicaDeDivulgacao", "fases", "etapasSemFase");
        JsonObject[] fases = Fases(resposta);
        fases.Should().HaveCount(2).And.AllSatisfy(static fase => Campos(fase).Should().BeEquivalentTo(
            "id", "codigo", "ordem", "produtos", "etapas", "unidadeResponsavel", "temPermissaoParaPublicar", "inicioDaFase"));
        fases.Select(SiglaDaUnidade).Should().Equal(UnidadesDeTeste.Ceps.Sigla, UnidadesDeTeste.Cga.Sigla);
        fases.Should().OnlyContain(static fase => !fase["temPermissaoParaPublicar"]!.GetValue<bool>(), "acompanhar o processo não permite publicar");
        ItensDas(fases).Should().HaveCount(5).And.Contain(
            [processo.Itens.PreliminarDaFase, processo.Itens.DefinitivoDaFase, processo.Itens.PreliminarDaEtapa, processo.Itens.DefinitivoDaEtapa]);
    }

    [Fact(DisplayName = "Quem só publica na unidade da habilitação recebe só essa fase, com a indicação de que pode publicar nela")]
    public async Task UnidadeDaFase_RecebeSoAFaseDela()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(UnidadeDaFase_RecebeSoAFaseDela));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);

        JsonObject resposta = await ItensAsync(processo.Client, NaFase, processo.ProcessoId);

        JsonObject fase = Fases(resposta).Should().ContainSingle().Subject;
        fase["codigo"]!.GetValue<string>().Should().Be(FaseDaCga);
        fase["temPermissaoParaPublicar"]!.GetValue<bool>().Should().BeTrue();
        SiglaDaUnidade(fase).Should().Be(UnidadesDeTeste.Cga.Sigla);
        ItensDas([fase]).Should().ContainSingle();
        resposta["etapasSemFase"]!.AsArray().Should().BeEmpty();
        DecisoesDe(NaFase, processo.ProcessoId).Should().BeEmpty("a leitura permitida não deixa registrada a negativa na unidade dona");
    }

    [Fact(DisplayName = "Quem não alcança fase alguma recebe o mesmo 404 do processo inexistente, e a negativa de cada alternativa fica registrada")]
    public async Task SemAlcance_MesmaRecusaDoInexistenteComRegistro()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(SemAlcance_MesmaRecusaDoInexistenteComRegistro));
        Guid[] fases = await FasesAsync(processo);

        using HttpResponseMessage existente = await LerAsync(processo.Client, NaFase, RotaDosItens(processo.ProcessoId), MidiaDosItens);
        using HttpResponseMessage inexistente = await LerAsync(processo.Client, NaFase, RotaDosItens(Guid.CreateVersion7()), MidiaDosItens);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(existente, "uniplus.selecao.processo_seletivo.nao_encontrado", HttpStatusCode.NotFound);
        (await CorpoSemOQueVariaPorPedidoAsync(existente)).Should().Be(await CorpoSemOQueVariaPorPedidoAsync(inexistente));
        RegistroDecisaoAcesso[] negativas = DecisoesDe(NaFase, processo.ProcessoId);
        negativas.Should().HaveCount(5).And.OnlyContain(static r => !r.Permitido);
        negativas.Where(static r => r.Permissao == PermissaoSelecao.ProcessosAcompanhar.Codigo).Should().ContainSingle();
        FasesNegadas(negativas, PermissaoSelecao.DocumentosDaFasePublicar).Should().BeEquivalentTo(fases);
        FasesNegadas(negativas, PermissaoSelecao.ClassificacaoConsultar).Should().BeEquivalentTo(fases);
    }

    [Fact(DisplayName = "Quem publica na unidade da fase e está inscrito no processo recebe 403 na lista dos itens")]
    public async Task InscritaNoProcesso_403()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(InscritaNoProcesso_403));
        await ConcederAsync(Inscrita, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        await AcessoAFaseDoProcessoEndpointTests.InscreverAsync(Servicos, processo.ProcessoId, await VersaoAsync(processo.ProcessoId), Inscrita);

        using HttpResponseMessage resposta = await LerAsync(processo.Client, Inscrita, RotaDosItens(processo.ProcessoId), MidiaDosItens);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(
            resposta, "uniplus.auth.impedido_por_inscricao_no_processo", HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a recusa da lista e a da publicação do item respondem 503")]
    public async Task RegistroIndisponivel_503()
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(RegistroIndisponivel_503));
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();

        using HttpResponseMessage daLista = await LerAsync(cliente, NaFase, RotaDosItens(processo.ProcessoId), MidiaDosItens);
        using HttpResponseMessage doItem = await LerAsync(
            cliente, NaFase, RotaDaPublicacao(processo.ProcessoId, processo.Itens.PreliminarDaFase, porBanca: false), MidiaDaPublicacao);

        daLista.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await daLista.Content.ReadAsStringAsync());
        doItem.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await doItem.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "A publicação do item de outra fase responde igual à do item e à do processo inexistentes")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PublicacaoDoItemDeOutraFase_MesmaRecusaDoInexistente(bool porBanca)
    {
        ProcessoComResultadosPreliminares processo = await ComHabilitacaoDaCgaAsync(nameof(PublicacaoDoItemDeOutraFase_MesmaRecusaDoInexistente));
        await ConcederAsync(NaFase, UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid item = processo.Itens.PreliminarDaFase;

        Guid chamada = await PublicarChamadaAsync(processo.ProcessoId);

        using HttpResponseMessage deOutraFase = await LerAsync(
            processo.Client, NaFase, RotaDaPublicacao(processo.ProcessoId, item, porBanca, chamada), MidiaDaPublicacao);
        using HttpResponseMessage semItem = await LerAsync(
            processo.Client, NaFase, RotaDaPublicacao(processo.ProcessoId, Guid.CreateVersion7(), porBanca, chamada), MidiaDaPublicacao);
        using HttpResponseMessage semProcesso = await LerAsync(processo.Client, NaFase, RotaDaPublicacao(Guid.CreateVersion7(), item, porBanca), MidiaDaPublicacao);

        await ConferirRecusaDoInexistenteAsync(deOutraFase, semItem, semProcesso);
        DecisoesDe(NaFase, processo.ProcessoId).Should().HaveCount(3, "a unidade dona e a da fase no item existente, e só a dona no inexistente");
    }

    private static async Task ConferirRecusaDoInexistenteAsync(
        HttpResponseMessage deOutraFase, HttpResponseMessage semItem, HttpResponseMessage semProcesso)
    {
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(deOutraFase, "uniplus.selecao.ato_do_processo.nao_encontrado", HttpStatusCode.NotFound);
        string recusa = await CorpoSemOQueVariaPorPedidoAsync(deOutraFase);
        (await CorpoSemOQueVariaPorPedidoAsync(semItem)).Should().Be(recusa);
        (await CorpoSemOQueVariaPorPedidoAsync(semProcesso)).Should().Be(recusa);
    }

    private static IEnumerable<Guid> FasesNegadas(RegistroDecisaoAcesso[] negativas, PermissaoSelecao permissao) =>
        negativas.Where(r => r.Permissao == permissao.Codigo).Select(static r => r.ResourceId!.Value);

    private Task<ProcessoComResultadosPreliminares> ComHabilitacaoDaCgaAsync(string nome) => ComHabilitacaoDaCgaAsync(_fixture, nome);

    /// <summary>
    /// Um processo publicado em que a fase de resultado é do CEPS e a de habilitação, com a convocação, é da CGA. A etapa da fase de
    /// resultado decide a classificação quando o preenchimento das vagas é declarado.
    /// </summary>
    internal static async Task<ProcessoComResultadosPreliminares> ComHabilitacaoDaCgaAsync(
        CascadingFixture fixture, string nome, bool comPreenchimentoAlteravel = false)
    {
        await TiposDeAtoSeeder.SemearTiposAsync(fixture.Factory.Services, [(TipoDaConvocacao, "Convocação", false)]);

        return await ProcessoComResultadosPreliminares.PublicadoAsync(
            fixture, nome, comPreenchimentoAlteravel, ajustar: static o => o with { FasesAdicionais = [Habilitacao()] });
    }

    private static FaseCronograma Habilitacao() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_habilitacao").Value!,
        FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital(FaseDaCga),
        new DecisoesDeCronogramaDaFase(
            2, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), UnidadesDeTeste.Cga),
        new PublicacoesDaFase([ProdutoDaFase.Criar(TipoDaConvocacao, papel: null)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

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

    private static async Task<Guid[]> FasesAsync(ProcessoComResultadosPreliminares processo) =>
        [.. (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(processo.Client, processo.ProcessoId))
            .GetProperty("fases").EnumerateArray().Select(static fase => fase.GetProperty("id").GetGuid())];

    private async Task<Guid> VersaoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().VersoesConfiguracao.AsNoTracking()
            .Where(v => v.ProcessoSeletivoId == processoId).Select(v => v.Id).SingleAsync();
    }

    private static string RotaDosItens(Guid processoId) => $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos";

    private async Task<Guid> PublicarChamadaAsync(Guid processoId)
    {
        Guid versao = await VersaoAsync(processoId);
        await using AsyncServiceScope escopo = Servicos.CreateAsyncScope();
        return await ChamadaDeTeste.PublicarAsync(escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>(), processoId, versao);
    }

    private static string RotaDaPublicacao(Guid processoId, Guid itemId, bool porBanca, Guid? chamada = null) =>
        $"{RotaDosItens(processoId)}/{itemId}/chamadas/{chamada ?? Guid.CreateVersion7()}{(porBanca ? $"/bancas/{Guid.CreateVersion7()}" : "")}/ciclos/1/publicacao";

    private static async Task<JsonObject> ItensAsync(HttpClient cliente, string contaId, Guid processoId)
    {
        using HttpResponseMessage resposta = await LerAsync(cliente, contaId, RotaDosItens(processoId), MidiaDosItens);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);

        return JsonNode.Parse(corpo)!.AsObject();
    }

    internal static async Task<HttpResponseMessage> LerAsync(HttpClient cliente, string contaId, string rota, string midia)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, contaId);
        pedido.Headers.TryAddWithoutValidation("Accept", midia);

        return await cliente.SendAsync(pedido);
    }

    private static IEnumerable<string> Campos(JsonObject objeto) => objeto.Select(static campo => campo.Key);

    private static JsonObject[] Fases(JsonObject resposta) => [.. resposta["fases"]!.AsArray().Select(static fase => fase!.AsObject())];

    private static string SiglaDaUnidade(JsonObject fase) => fase["unidadeResponsavel"]!["sigla"]!.GetValue<string>();

    private static IEnumerable<Guid> ItensDas(JsonObject[] fases) =>
        fases.Concat(fases.SelectMany(static fase => fase["etapas"]!.AsArray()).Select(static etapa => etapa!.AsObject()))
            .SelectMany(static lugar => lugar["produtos"]!.AsArray()).Select(static item => item!["id"]!.GetValue<Guid>());

    internal static async Task<string> CorpoSemOQueVariaPorPedidoAsync(HttpResponseMessage resposta)
    {
        JsonObject corpo = JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject();
        corpo.Remove("instance");
        corpo.Remove("traceId");

        return $"{(int)resposta.StatusCode} {corpo.ToJsonString()}";
    }
}
