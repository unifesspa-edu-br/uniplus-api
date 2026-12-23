namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>A retificação que passa a oferecer a vaga à 2ª opção antes de remanejá-la troca duas regras ao mesmo tempo.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class TrocaDaOrdemDeAlocacaoNaRetificacaoEndpointTests(CascadingFixture fixture)
{
    private const string DepoisDaSegundaOpcao = "REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO";
    private const string CampoDaVersao = "/classificacao/regraOrdemAlocacao/versao";
    private const string CampoDoMomento = "/preenchimentoDasVagas/regraDoMomentoDoRemanejamento";

    [Fact(DisplayName = "Antes do resultado da classificação, a retificação troca a versão da ordem de alocação e o momento, e a versão anterior não muda")]
    public async Task Enviar_AsDuasRegras_PublicaAVersaoNova()
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync(nameof(Enviar_AsDuasRegras_PublicaAVersaoNova));
        VersaoConfiguracao anterior = (await VersoesEmOrdemAsync(fixture, processo.ProcessoId)).Single();
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoAsync(processo, trocaOMomento: true);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo.ProcessoId);
        versoes.Select(Regras).Should().Equal(("v1", "REMANEJAMENTO_NA_HORA"), ("v2", DepoisDaSegundaOpcao));
        versoes[0].HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        versoes[0].ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
    }

    [Fact(DisplayName = "Trocar só a versão da ordem de alocação é recusado, porque ela não combina com o momento publicado")]
    public async Task Enviar_SoAOrdem_RecusaSemGravar()
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync(nameof(Enviar_SoAOrdem_RecusaSemGravar));

        await RecusarSemGravarAsync(processo, trocaOMomento: false, ("uniplus.selecao.preenchimento_das_vagas.alocacao_nao_combina_com_o_momento", CampoDoMomento));
    }

    [Fact(DisplayName = "Depois do resultado preliminar da classificação, a troca das duas regras é recusada nos dois campos")]
    public async Task Enviar_ComResultadoDaClassificacao_RecusaSemGravar()
    {
        ProcessoComResultadosPreliminares processo = await CriarProcessoAsync(nameof(Enviar_ComResultadoDaClassificacao_RecusaSemGravar));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa);

        await RecusarSemGravarAsync(processo, trocaOMomento: true,
            ("uniplus.selecao.retificacao.ordem_de_alocacao_com_resultado_da_classificacao_nao_muda", CampoDaVersao),
            ("uniplus.selecao.retificacao.preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda", $"{CampoDoMomento}/codigo"));
    }

    private static async Task RecusarSemGravarAsync(ProcessoComResultadosPreliminares processo, bool trocaOMomento, params (string Codigo, string Campo)[] causas)
    {
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoAsync(processo, trocaOMomento);
        EstadoGravadoDoProcesso antes = await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId);

        using HttpResponseMessage resposta = await pedido.EnviarAsync(processo.Client);

        RecusaLida recusa = await RecusaLida.DeAsync(resposta);
        recusa.Causas.Select(static causa => (causa.Codigo, causa.Campo)).Should().BeEquivalentTo(causas);
        (await EstadoGravadoDoProcesso.LerAsync(processo.Api, processo.ProcessoId)).Should().BeEquivalentTo(antes);
    }

    private static async Task<PedidoDaRetificacaoComCiclosNovos> PedidoAsync(ProcessoComResultadosPreliminares processo, bool trocaOMomento)
    {
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoDaRetificacaoComCiclosNovos.DaVersaoVigenteAsync(processo, diasNoFimDaFase: 0);
        JsonNode configuracao = pedido.Corpo["configuracao"]!;
        configuracao["classificacao"]!["regraOrdemAlocacao"]!["versao"] = "v2";
        if (trocaOMomento) configuracao["preenchimentoDasVagas"]!["regraDoMomentoDoRemanejamento"]!["codigo"] = DepoisDaSegundaOpcao;
        return pedido;
    }

    private static (string Alocacao, string Momento) Regras(VersaoConfiguracao versao)
    {
        JsonNode registro = JsonNode.Parse(versao.ConfiguracaoCongelada)!;
        return (registro["classificacao"]!["regraOrdemAlocacao"]!["versao"]!.GetValue<string>(),
            registro["preenchimentoDasVagas"]!["regraDoMomentoDoRemanejamento"]!["codigo"]!.GetValue<string>());
    }

    private Task<ProcessoComResultadosPreliminares> CriarProcessoAsync(string nome) =>
        ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome, comPreenchimentoAlteravel: true);
}
