namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDasRecusasDoDocumentoEDoTipoNoEdital;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDaRetificacaoComCiclosNovos;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ProcessoComResultadosPreliminares;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// Como o pedido da retificação leva <c>ciclosNovos</c> até a conferência: ausente, nulo e vazio valem o mesmo, a mesma chave de
/// idempotência com o mesmo corpo devolve a mesma resposta e a com outros ciclos é recusada, a pessoa sem permissão não vê a
/// conferência do corpo, e cada item chega na posição e no lugar que o pedido declarou.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PedidoComCiclosNovosNaRetificacaoEndpointTests
{
    private const int DiasDeProrrogacao = 10;

    private readonly CascadingFixture _fixture;

    public PedidoComCiclosNovosNaRetificacaoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory(DisplayName = "A lista de ciclos novos ausente, nula ou vazia dá o mesmo resultado: a retificação é aceita e guarda a lista vazia")]
    [InlineData("ausente")]
    [InlineData("nula")]
    [InlineData("vazia")]
    public async Task ListaAusenteNulaOuVazia_DaOMesmoResultado(string forma)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, $"{nameof(ListaAusenteNulaOuVazia_DaOMesmoResultado)} {forma}");
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, DiasDeProrrogacao);
        ComALista(pedido.Corpo, forma);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(_fixture, processo.ProcessoId);
        versoes.Should().HaveCount(2);
        ApoioDoEnvelopeCodec.Reidratado(versoes[1]).Retificacao!.CiclosNovos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A mesma chave com o mesmo corpo e ciclos devolve a mesma resposta e uma só versão nova; a mesma chave com outros ciclos é recusada como corpo diferente")]
    public async Task MesmaChave_MesmoCorpoRepete_OutrosCiclosSaoRecusados()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(MesmaChave_MesmoCorpoRepete_OutrosCiclosSaoRecusados));
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, DiasDeProrrogacao)).Declarando(PreliminarDaFase());
        string chave = Guid.CreateVersion7().ToString("N");

        using HttpResponseMessage primeira = await pedido.EnviarAsync(processo.Client, chave);
        using HttpResponseMessage repeticao = await pedido.EnviarAsync(processo.Client, chave);

        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent, await primeira.Content.ReadAsStringAsync());
        repeticao.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repeticao.Headers.ETag!.Tag.Should().Be(primeira.Headers.ETag!.Tag, "a repetição devolve a resposta guardada da chave");
        (await VersoesAsync(_fixture, processo.ProcessoId)).Should().Be(2, "a repetição não cria outra versão");
        await ConferirQueOutrosCiclosComAMesmaChaveSaoRecusadosAsync(processo, pedido, chave);
    }

    [Fact(DisplayName = "Sem a permissão no processo a resposta é a do processo não encontrado, mesmo com ciclosNovos inválido, e o corpo não é conferido")]
    public async Task SemPermissao_RecusaAntesDeConferirOCorpo()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(SemPermissao_RecusaAntesDeConferirOCorpo));
        await new ConcessoesDasPersonas(_fixture).RemoverDaAsync(PersonasDoAcesso.Leandro);
        object corpo = new { motivo = "Correção do prazo", ciclosNovos = new object?[] { null } };

        using HttpResponseMessage resposta = await new RequisicoesAutenticadas(_fixture).SendAsync(
            PersonasDoAcesso.Leandro, HttpMethod.Post, $"/api/selecao/processos-seletivos/{processo.ProcessoId}/retificacoes", corpo);

        await ConferirProcessoNaoEncontradoAsync(resposta);
        (await VersoesAsync(_fixture, processo.ProcessoId)).Should().Be(1);
    }

    [Fact(DisplayName = "Um item de fase e um de etapa chegam cada um no seu lugar: os dois preliminares publicados são aceitos e guardados, a etapa antes da fase")]
    public async Task ItemDeFaseEItemDeEtapa_ChegamNoLugarDeclarado()
    {
        ProcessoComResultadosPreliminares processo = await PublicadoComOPreliminarDaFaseAsync(nameof(ItemDeFaseEItemDeEtapa_ChegamNoLugarDeclarado));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa);
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, DiasDeProrrogacao)).Declarando(PreliminarDaFase(), PreliminarDaEtapa());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        IdentidadeDoItemDoEdital daFase = await processo.IdentidadeAsync(processo.Itens.PreliminarDaFase);
        IdentidadeDoItemDoEdital daEtapa = await processo.IdentidadeAsync(processo.Itens.PreliminarDaEtapa);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(_fixture, processo.ProcessoId);
        EnvelopeReidratado envelope = ApoioDoEnvelopeCodec.Reidratado(versoes[1]);
        envelope.Retificacao!.CiclosNovos.Should().Equal([daEtapa, daFase], "o bloco guarda os ciclos pela identidade do item, e não pela ordem do pedido");
    }

    [Fact(DisplayName = "Cada recusa aponta a posição que o item tem no pedido e cita o tipo de ato dele, na ordem do pedido")]
    public async Task PosicaoDoItemNoPedido_EAQueARecusaApontaComOTipoDele()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(PosicaoDoItemNoPedido_EAQueARecusaApontaComOTipoDele));
        PedidoDaRetificacaoComCiclosNovos pedido = (await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0)).Declarando(PreliminarDaEtapa(), DefinitivoDaFase());

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        CausaLida[] causas = [.. (await DeAsync(resposta)).Causas];
        causas.Select(static causa => (causa.Codigo, causa.Campo)).Should().Equal(
            (CicloNovoSemPreliminarAberto, "ciclosNovos[0]"), (CicloNovoSemPreliminarAberto, "ciclosNovos[1]"));
        causas[0].Mensagem.Should().Contain(NomeDoTipoDaEtapa);
        causas[1].Mensagem.Should().Contain(NomeDoTipoDaFase);
    }

    [Fact(DisplayName = "Mais de 100 itens em ciclosNovos é recusado com 422 no campo da lista")]
    public async Task MaisDeCemItens_Retorna422NoCampoDaLista()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nameof(MaisDeCemItens_Retorna422NoCampoDaLista));
        PedidoDaRetificacaoComCiclosNovos pedido = await DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        pedido.Declarando([.. Enumerable.Range(0, 101).Select(static _ => (JsonNode?)PreliminarDaFase())]);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        CausaLida causa = (await DeAsync(resposta)).Causas.Should().ContainSingle().Which;
        causa.Codigo.Should().Be("uniplus.validacao.tamanho");
        causa.Campo.Should().Be("ciclosNovos");
        (await VersoesAsync(_fixture, processo.ProcessoId)).Should().Be(1);
    }

    private static void ComALista(JsonObject corpo, string forma)
    {
        if (forma == "nula")
        {
            corpo["ciclosNovos"] = null;
        }
        else if (forma == "vazia")
        {
            corpo["ciclosNovos"] = Lista();
        }
    }

    private static async Task ConferirQueOutrosCiclosComAMesmaChaveSaoRecusadosAsync(
        ProcessoComResultadosPreliminares processo, PedidoDaRetificacaoComCiclosNovos pedido, string chave)
    {
        pedido.Declarando();

        using HttpResponseMessage outros = await pedido.EnviarAsync(processo.Client, chave);

        (await DeAsync(outros)).Causas.Should().ContainSingle().Which.Codigo.Should().Be("uniplus.idempotency.body_mismatch");
    }

    private async Task<ProcessoComResultadosPreliminares> PublicadoComOPreliminarDaFaseAsync(string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(_fixture, nome);
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);

        return processo;
    }
}
