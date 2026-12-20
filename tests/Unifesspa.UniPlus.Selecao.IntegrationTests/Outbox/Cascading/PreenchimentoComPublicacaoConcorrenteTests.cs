namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PreenchimentoComPublicacaoConcorrenteTests(CascadingFixture fixture)
{
    private const string CodigoDaRecusa = "uniplus.selecao.retificacao.preenchimento_das_vagas_com_resultado_da_classificacao_nao_muda";

    [Fact]
    public async Task PublicacaoPrimeiro_RetificacaoEsperaERecusaSemGravar()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CriarAsync(nameof(PublicacaoPrimeiro_RetificacaoEsperaERecusaSemGravar));
        (Task<HttpResponseMessage> publicacao, int identificadorDaConexaoQueSegura) = await PublicarRetendoAsync(cenario);
        Task<HttpResponseMessage> retificacao = await EnviarRetificacaoAsync(cenario);
        await cenario.AguardarOutraOperacaoEsperandoAsync(identificadorDaConexaoQueSegura);
        retificacao.IsCompleted.Should().BeFalse();
        cenario.RetencaoDaPublicacao.Liberar();
        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using HttpResponseMessage recusa = await retificacao;
        (await RecusaLida.DeAsync(recusa)).Causas.Should().Contain(e => e.Codigo == CodigoDaRecusa);
        (await VersoesAsync(fixture, cenario.Processo.ProcessoId)).Should().Be(1);
        IReadOnlyList<(string Tipo, string? Item)> atos = await EstadoGravadoDoProcesso.AtosEmOrdemDeRegistroAsync(cenario.Servicos, cenario.Processo.ProcessoId);
        atos.Should().NotContain(ato => ato.Tipo == DadosDoAtoDeTeste.TipoRetificacao);
    }

    [Fact]
    public async Task RetificacaoPrimeiro_PublicacaoEsperaERegistraAtoDepoisDaRetificacao()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CriarAsync(nameof(RetificacaoPrimeiro_PublicacaoEsperaERegistraAtoDepoisDaRetificacao));
        (Task<HttpResponseMessage> retificacao, int identificadorDaConexaoQueSegura) = await RetificarRetendoAsync(cenario);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(cenario.Processo.Itens.PreliminarDaEtapa, await cenario.Processo.DocumentoDoItemAsync());
        await cenario.AguardarOutraOperacaoEsperandoAsync(identificadorDaConexaoQueSegura);
        publicacao.IsCompleted.Should().BeFalse();
        cenario.RetencaoDaRetificacao.Liberar();
        await ConferirRespostasAsync(retificacao, publicacao);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, cenario.Processo.ProcessoId);
        versoes.Should().HaveCount(2);
        versoes[1].NumeroVersao.Should().Be(2);
        JsonNode.Parse(versoes[1].ConfiguracaoCongelada)!["preenchimentoDasVagas"]!["ordemDeOcupacao"]!.AsArray()
            .Select(item => item!.GetValue<string>()).Should().Equal("AC_PCD", "AC");
        await ConferirOrdemDosAtosAsync(cenario);
    }

    private static async Task ConferirRespostasAsync(Task<HttpResponseMessage> retificacao, Task<HttpResponseMessage> publicacao)
    {
        using HttpResponseMessage respostaDaRetificacao = await retificacao;
        respostaDaRetificacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await respostaDaRetificacao.Content.ReadAsStringAsync());
        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private Task<CenarioDaPublicacaoConcorrenteComARetificacao> CriarAsync(string nome) =>
        CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(fixture, nome, comPreenchimentoAlteravel: true);

    private static async Task<(Task<HttpResponseMessage>, int)> PublicarRetendoAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        Guid documento = await processo.DocumentoDoItemAsync();
        IdentidadeDoItemDoEdital item = await processo.IdentidadeAsync(processo.Itens.PreliminarDaEtapa);
        cenario.RetencaoDaPublicacao.Armar(processo.ProcessoId, item.Chave);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(processo.Itens.PreliminarDaEtapa, documento);
        Task<int> retida = cenario.RetencaoDaPublicacao.AguardarRetidaAsync();
        await Task.WhenAny(retida, publicacao);
        publicacao.IsCompleted.Should().BeFalse();
        return (publicacao, await retida);
    }

    private static async Task<(Task<HttpResponseMessage>, int)> RetificarRetendoAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        cenario.RetencaoDaRetificacao.Armar(cenario.Processo.ProcessoId, ComportamentoNaConfirmacao.Reter);
        Task<HttpResponseMessage> retificacao = await EnviarRetificacaoAsync(cenario);
        Task<ConteudoDaTransacaoDaRetificacao> retida = cenario.RetencaoDaRetificacao.AguardarObservadoAsync();
        await Task.WhenAny(retida, retificacao);
        retificacao.IsCompleted.Should().BeFalse();
        return (retificacao, (await retida).PidDaConexao);
    }

    private static async Task<Task<HttpResponseMessage>> EnviarRetificacaoAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        PedidoDaRetificacaoComCiclosNovos pedido = await PedidoDaRetificacaoComCiclosNovos.DaVersaoVigenteAsync(cenario.Processo, diasNoFimDaFase: 0);
        pedido.Corpo["configuracao"]!["preenchimentoDasVagas"]!["ordemDeOcupacao"] = new JsonArray("AC_PCD", "AC");
        return pedido.EnviarAsync(cenario.Cliente);
    }

    private static async Task ConferirOrdemDosAtosAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        IdentidadeDoItemDoEdital item = await cenario.Processo.IdentidadeAsync(cenario.Processo.Itens.PreliminarDaEtapa);
        IReadOnlyList<(string Tipo, string? Item)> atos = await EstadoGravadoDoProcesso.AtosEmOrdemDeRegistroAsync(cenario.Servicos, cenario.Processo.ProcessoId);
        atos.Select(ato => ato.Item).Should().EndWith(item.Chave);
        atos[^2].Tipo.Should().Be(DadosDoAtoDeTeste.TipoRetificacao);
    }
}
