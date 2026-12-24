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
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.LeituraDosItensPelaUnidadeDaFaseEndpointTests;

/// <summary>
/// A lista dos itens previstos, contra o host real, para quem consulta a classificação na unidade da fase. No processo de teste a
/// fase de resultado é do CEPS, e só a etapa dela decide a classificação; a de habilitação é da CGA e não a decide.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class LeituraDosItensPelaClassificacaoEndpointTests : IAsyncLifetime
{
    private const string Consulta = "betina.neves";
    private const string Inscrita = "caroline.lima";
    private const string MidiaDosItens = "application/vnd.uniplus.produtos-previstos-do-processo.v1+json";
    private const string MidiaDaPublicacao = "application/vnd.uniplus.publicacao-prevista-do-processo.v1+json";
    private const string MidiaDosAtos = "application/vnd.uniplus.ato-do-processo.v1+json";
    private const string MidiaDosCalculos = "application/vnd.uniplus.calculo-da-classificacao-do-item.v1+json";
    private const string ProcessoNaoEncontrado = "uniplus.selecao.processo_seletivo.nao_encontrado";
    private const string AtoNaoEncontrado = "uniplus.selecao.ato_do_processo.nao_encontrado";

    private static readonly Guid Ceps = UnidadesDeTeste.Ceps.OrigemId;
    private static readonly Guid Cga = UnidadesDeTeste.Cga.OrigemId;

    private readonly CascadingFixture _fixture;

    public LeituraDosItensPelaClassificacaoEndpointTests(CascadingFixture fixture) => _fixture = fixture;

    private IServiceProvider Servicos => _fixture.Factory.Services;

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { Consulta, Inscrita })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(Servicos, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "Quem só consulta a classificação recebe só os itens que a decidem, sem poder publicar, e deixa um registro de acesso")]
    public async Task SoClassificacao_RecebeSoOsItensQueADecidem()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(SoClassificacao_RecebeSoOsItensQueADecidem));
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);

        JsonObject resposta = await ItensAsync(processo, Consulta);

        resposta["nomeDoProcesso"]!.GetValue<string>().Should().Contain(nameof(SoClassificacao_RecebeSoOsItensQueADecidem));
        JsonNode fase = resposta["fases"]!.AsArray().Should().ContainSingle().Subject!;
        fase["produtos"]!.AsArray().Should().BeEmpty("o resultado da homologação não decide a classificação");
        fase["temPermissaoParaPublicar"]!.GetValue<bool>().Should().BeFalse();
        Itens(resposta).Should().BeEquivalentTo([processo.Itens.PreliminarDaEtapa, processo.Itens.DefinitivoDaEtapa]);
        resposta["etapasSemFase"]!.AsArray().Should().BeEmpty();
        RegistroDecisaoAcesso registro = DecisoesDe(Consulta, processo.ProcessoId).Should().ContainSingle().Subject;
        (registro.Permissao, registro.Permitido, registro.ResourceId).Should().Be(
            (PermissaoSelecao.ClassificacaoConsultar.Codigo, true, fase["id"]!.GetValue<Guid>()));
    }

    [Fact(DisplayName = "Todo item listado a quem consulta a classificação é aceito pela rota dos cálculos")]
    public async Task ItensListados_AceitosPelaRotaDosCalculos()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(ItensListados_AceitosPelaRotaDosCalculos));
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);
        Guid[] itens = [.. Itens(await ItensAsync(processo, Consulta))];

        itens.Should().NotBeEmpty();
        foreach (Guid item in itens)
        {
            using HttpResponseMessage resposta = await LerAsync(
                processo.Client, Consulta, $"{RotaDosItens(processo.ProcessoId)}/{item}/calculos-da-classificacao", MidiaDosCalculos);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        }
    }

    [Fact(DisplayName = "Quem publica na habilitação e consulta a classificação na fase de resultado recebe a primeira inteira e, da outra, só o que a decide")]
    public async Task PublicaEConsulta_Soma()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(PublicaEConsulta_Soma));
        await ConcederAsync(Consulta, Cga, PermissaoSelecao.DocumentosDaFasePublicar);
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);

        JsonObject resposta = await ItensAsync(processo, Consulta);

        resposta["fases"]!.AsArray().Select(static f => f!["temPermissaoParaPublicar"]!.GetValue<bool>()).Should().Equal(false, true);
        Itens(resposta).Should().HaveCount(3).And.Contain([processo.Itens.PreliminarDaEtapa, processo.Itens.DefinitivoDaEtapa])
            .And.NotContain([processo.Itens.PreliminarDaFase, processo.Itens.DefinitivoDaFase]);
        DecisoesDe(Consulta, processo.ProcessoId).Should().BeEmpty("é a permissão de publicar que dá a entrada");
    }

    [Fact(DisplayName = "Quem também acompanha o processo recebe todos os itens e não deixa registro de acesso")]
    public async Task TambemAcompanha_RecebeTudoSemRegistro()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(TambemAcompanha_RecebeTudoSemRegistro));
        await ConcederAsync(Consulta, await UnidadeDonaAsync(processo.ProcessoId), PermissaoSelecao.ProcessosAcompanhar);
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);

        Itens(await ItensAsync(processo, Consulta)).Should().HaveCount(5);

        DecisoesDe(Consulta, processo.ProcessoId).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase alcançada sem item que decida a classificação responde 200 com a lista vazia")]
    public async Task FaseSemItemDaClassificacao_ListaVazia()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(FaseSemItemDaClassificacao_ListaVazia));
        await ConcederAsync(Consulta, Cga, PermissaoSelecao.ClassificacaoConsultar);

        JsonObject resposta = await ItensAsync(processo, Consulta);

        resposta["fases"]!.AsArray().Should().BeEmpty();
        resposta["etapasSemFase"]!.AsArray().Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem consulta a classificação só em outra unidade recebe o mesmo 404 do processo inexistente")]
    public async Task OutraUnidade_404()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(OutraUnidade_404));
        await ConcederAsync(Consulta, Guid.CreateVersion7(), PermissaoSelecao.ClassificacaoConsultar);

        using HttpResponseMessage existente = await LerAsync(processo.Client, Consulta, RotaDosItens(processo.ProcessoId), MidiaDosItens);
        using HttpResponseMessage inexistente = await LerAsync(processo.Client, Consulta, RotaDosItens(Guid.CreateVersion7()), MidiaDosItens);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(existente, ProcessoNaoEncontrado, HttpStatusCode.NotFound);
        (await CorpoSemOQueVariaPorPedidoAsync(existente)).Should().Be(await CorpoSemOQueVariaPorPedidoAsync(inexistente));
    }

    [Fact(DisplayName = "Consultar a classificação não abre a lista de atos, o ato, a publicação do item nem o pedido de publicá-lo")]
    public async Task OutrasRotas_ContinuamRecusadas()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(OutrasRotas_ContinuamRecusadas));
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);
        Guid edital = await PublicacaoPeloEndpointDeTeste.ObterAtoIdAsync(processo.Api, processo.ProcessoId);
        string atos = $"/api/selecao/processos-seletivos/{processo.ProcessoId}/atos";
        string publicacao = $"{RotaDosItens(processo.ProcessoId)}/{processo.Itens.PreliminarDaEtapa}/chamadas/{Guid.CreateVersion7()}/ciclos/1/publicacao";

        await ExigirNaoEncontradoAsync(await LerAsync(processo.Client, Consulta, atos, MidiaDosAtos), ProcessoNaoEncontrado);
        await ExigirNaoEncontradoAsync(await LerAsync(processo.Client, Consulta, $"{atos}/{edital}", MidiaDosAtos), AtoNaoEncontrado);
        await ExigirNaoEncontradoAsync(await LerAsync(processo.Client, Consulta, publicacao, MidiaDaPublicacao), AtoNaoEncontrado);
        await ExigirNaoEncontradoAsync(
            await PedirAPublicacaoAsync(processo, processo.Itens.PreliminarDaEtapa), "uniplus.selecao.ato_do_processo.produto_nao_declarado");
    }

    [Fact(DisplayName = "Quem consulta a classificação e está inscrito no processo recebe 403")]
    public async Task InscritaNoProcesso_403()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(InscritaNoProcesso_403));
        await ConcederAsync(Inscrita, Ceps, PermissaoSelecao.ClassificacaoConsultar);
        await AcessoAFaseDoProcessoEndpointTests.InscreverAsync(Servicos, processo.ProcessoId, await VersaoAsync(processo.ProcessoId), Inscrita);

        using HttpResponseMessage resposta = await LerAsync(processo.Client, Inscrita, RotaDosItens(processo.ProcessoId), MidiaDosItens);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.auth.impedido_por_inscricao_no_processo", HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "Com o registro de acesso indisponível, a lista responde 503 mesmo a quem pode consultar a classificação")]
    public async Task RegistroIndisponivel_503()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(RegistroIndisponivel_503));
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);
        await using WebApplicationFactory<HostAssemblyMarker> comFalha = _fixture.Factory.WithWebHostBuilder(static construtor =>
            construtor.ConfigureServices(static servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>())));
        using HttpClient cliente = comFalha.CreateClient();

        using HttpResponseMessage resposta = await LerAsync(cliente, Consulta, RotaDosItens(processo.ProcessoId), MidiaDosItens);

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, await resposta.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "A unidade trocada no processo, sem retificação publicada, não muda quem recebe os itens da classificação")]
    public async Task UnidadeTrocadaSemPublicar_ValeADaVersaoVigente()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoAsync(nameof(UnidadeTrocadaSemPublicar_ValeADaVersaoVigente));
        await ConcederAsync(Consulta, Ceps, PermissaoSelecao.ClassificacaoConsultar);
        await using (AsyncServiceScope escopo = Servicos.CreateAsyncScope())
        {
            int trocadas = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().Database.ExecuteSqlAsync(
                $"UPDATE selecao.fases_cronograma SET unidade_responsavel_origem_id = {Cga} WHERE processo_seletivo_id = {processo.ProcessoId}");
            trocadas.Should().Be(2);
        }

        Itens(await ItensAsync(processo, Consulta)).Should().BeEquivalentTo([processo.Itens.PreliminarDaEtapa, processo.Itens.DefinitivoDaEtapa]);
    }

    private Task<ProcessoComResultadosPreliminares> PublicadoAsync(string nome) => ComHabilitacaoDaCgaAsync(_fixture, nome, comPreenchimentoAlteravel: true);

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

    private static string RotaDosItens(Guid processoId) => $"/api/selecao/processos-seletivos/{processoId}/produtos-previstos";

    private static async Task<JsonObject> ItensAsync(ProcessoComResultadosPreliminares processo, string contaId)
    {
        using HttpResponseMessage resposta = await LerAsync(processo.Client, contaId, RotaDosItens(processo.ProcessoId), MidiaDosItens);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);

        return JsonNode.Parse(corpo)!.AsObject();
    }

    private static IEnumerable<Guid> Itens(JsonObject resposta)
    {
        JsonNode[] fases = [.. resposta["fases"]!.AsArray().Select(static fase => fase!)];
        return fases.Concat(fases.SelectMany(static fase => fase["etapas"]!.AsArray()).Select(static etapa => etapa!))
            .SelectMany(static lugar => lugar["produtos"]!.AsArray()).Select(static item => item!["id"]!.GetValue<Guid>());
    }

    private static async Task<HttpResponseMessage> PedirAPublicacaoAsync(ProcessoComResultadosPreliminares processo, Guid itemId)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"{RotaDosItens(processo.ProcessoId)}/{itemId}/publicacoes", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, Consulta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.CreateVersion7().ToString("N"));
        pedido.Content = new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao().Corpo(await processo.DocumentoDoItemAsync());

        return await processo.Client.SendAsync(pedido);
    }

    private static async Task ExigirNaoEncontradoAsync(HttpResponseMessage resposta, string codigo)
    {
        using (resposta)
        {
            await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, codigo, HttpStatusCode.NotFound);
        }
    }
}
