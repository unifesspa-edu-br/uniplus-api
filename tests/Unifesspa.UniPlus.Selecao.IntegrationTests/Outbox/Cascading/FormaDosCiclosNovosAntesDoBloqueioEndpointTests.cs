namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDaRetificacaoComCiclosNovos;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;

/// <summary>
/// A forma de <c>ciclosNovos</c> é conferida antes de a retificação pedir a trava do processo: com outra operação retendo a linha
/// do processo e a espera limitada a poucos milissegundos, cada recusa de forma ainda volta como 422 no item do pedido, e nunca como
/// 503 de espera esgotada.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class FormaDosCiclosNovosAntesDoBloqueioEndpointTests : IAsyncLifetime
{
    private const string Obrigatorio = "uniplus.validacao.obrigatorio";
    private const string Regra = "uniplus.validacao.regra";

    private readonly CascadingFixture _fixture;
    private readonly CenarioDeEsperaPelaTrava _cenario;

    public FormaDosCiclosNovosAntesDoBloqueioEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _cenario = CenarioDeEsperaPelaTrava.Criar(fixture);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _cenario.DisposeAsync();

    [Fact(DisplayName = "Item nulo, duas chaves de lugar, nenhuma chave e papel ausente são recusados com 422 em ciclosNovos[i] enquanto outra operação retém o processo")]
    public async Task FormaInvalida_Retorna422NoItemSemEsperarATrava()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(FormaInvalida_Retorna422NoItemSemEsperarATrava));
        await using ConexaoQueTravaOProcesso outraOperacao = await ConexaoQueTravaOProcesso.TravarAsync(_cenario.Services, processo.ProcessoId);
        using HttpClient cliente = _cenario.Host.CreateClient();
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);

        await ConferirAsync(cliente, pedido, [null], (Obrigatorio, "ciclosNovos[0]"));
        await ConferirAsync(cliente, pedido, [Ciclo("fase_a", "etapa_a", "TIPO", Preliminar)], (Regra, "ciclosNovos[0]"));
        await ConferirAsync(cliente, pedido, [Ciclo(null, null, "TIPO", Preliminar)], (Regra, "ciclosNovos[0]"));
        await ConferirAsync(cliente, pedido, [PreliminarDaFase(), Ciclo("fase_a", null, "TIPO", null)], (Obrigatorio, "ciclosNovos[1].papel"));
        await outraOperacao.DesfazerAsync();
    }

    [Fact(DisplayName = "As recusas de forma de vários itens voltam juntas, cada uma na posição do item, e depois das do documento")]
    public async Task FormaDeVariosItens_VoltamJuntasNaPosicaoDeCada()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(FormaDeVariosItens_VoltamJuntasNaPosicaoDeCada));
        await using ConexaoQueTravaOProcesso outraOperacao = await ConexaoQueTravaOProcesso.TravarAsync(_cenario.Services, processo.ProcessoId);
        using HttpClient cliente = _cenario.Host.CreateClient();
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        pedido.Corpo.Remove("configuracao");

        await ConferirAsync(
            cliente, pedido, [null, Ciclo("fase_a", "etapa_a", "TIPO", Preliminar)],
            (Obrigatorio, "configuracao"), (Obrigatorio, "ciclosNovos[0]"), (Regra, "ciclosNovos[1]"));
        await outraOperacao.DesfazerAsync();
    }

    [Fact(DisplayName = "Documento da configuração e ciclo novo recusados voltam juntos com o documento do edital e o ato que faltam, nessa ordem")]
    public async Task CorpoRecusadoEEditalIncompleto_VoltamJuntos()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(CorpoRecusadoEEditalIncompleto_VoltamJuntos));
        using HttpClient cliente = _cenario.Host.CreateClient();
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        pedido.Corpo.Remove("configuracao");
        pedido.Corpo.Remove("documentoEditalId");
        pedido.Corpo.Remove("ato");

        await ConferirAsync(
            cliente, pedido, [null],
            (Obrigatorio, "configuracao"), (Obrigatorio, "ciclosNovos[0]"), (Obrigatorio, "documentoEditalId"), (Obrigatorio, "ato"));
    }

    [Fact(DisplayName = "Com a forma recusada, o documento do edital que não existe e o tipo do ato desconhecido saem juntos, sem esperar a trava")]
    public async Task FormaRecusadaComValoresPresentesRecusados_VoltamJuntos()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(FormaRecusadaComValoresPresentesRecusados_VoltamJuntos));
        await using ConexaoQueTravaOProcesso outraOperacao = await ConexaoQueTravaOProcesso.TravarAsync(_cenario.Services, processo.ProcessoId);
        using HttpClient cliente = _cenario.Host.CreateClient();
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        pedido.Corpo.Remove("configuracao");
        pedido.Corpo["documentoEditalId"] = Guid.CreateVersion7();
        pedido.Corpo["ato"]!["tipoAtoCodigo"] = "TIPO_QUE_NAO_EXISTE";
        pedido.Corpo["anexos"] = new JsonArray(new JsonObject { ["documentoId"] = Guid.CreateVersion7(), ["nome"] = "Anexo de outro processo" });
        pedido.Declarando([null]);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(cliente).WaitAsync(CenarioDeEsperaPelaTrava.EsperaDoTeste);

        (await DeAsync(resposta)).Causas.Select(static causa => causa.Campo).Should().Equal("configuracao", "ciclosNovos[0]", "documentoEditalId", "ato.tipoAtoCodigo", "anexos[0].documentoId");
        await outraOperacao.DesfazerAsync();
    }

    private static async Task ConferirAsync(
        HttpClient cliente, PedidoDaRetificacaoComCiclosNovos pedido, JsonNode?[] ciclos, params (string Codigo, string Campo)[] esperadas)
    {
        pedido.Declarando(ciclos);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(cliente).WaitAsync(CenarioDeEsperaPelaTrava.EsperaDoTeste);

        (await DeAsync(resposta)).Causas.Select(static causa => (causa.Codigo, causa.Campo)).Should().Equal(esperadas.Select(static e => (e.Codigo, (string?)e.Campo)));
    }
}
