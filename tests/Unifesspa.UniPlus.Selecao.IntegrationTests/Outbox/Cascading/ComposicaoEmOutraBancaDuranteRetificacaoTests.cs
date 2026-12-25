namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
public sealed class ComposicaoEmOutraBancaDuranteRetificacaoTests(CascadingFixture fixture)
{
    // A confirmação bloqueia todas as bancas da mesma análise; só a banca de outra análise a deixa concluir durante a retificação.
    private const string BancaDeOutraAnalise = "BANCA_HOMOLOGACAO_INSCRICOES";

    [Fact]
    public async Task Confirmar_RetificacaoRetidaEmOutraBanca_ConcluiSemBloqueio()
    {
        await using CenarioDaRetificacaoConcorrenteComAComposicao retificacao = new(fixture);
        await using CenarioDaComposicaoConcorrenteComARetirada composicao = new(fixture);
        (_, Guid processo, Guid fase, Guid mantida, _, JsonObject vigente, _) = await new CenarioDeProcessoComDuasBancas(fixture)
            .PublicarComDuasBancasAsync(nameof(Confirmar_RetificacaoRetidaEmOutraBanca_ConcluiSemBloqueio), retificacao.Cliente,
                tipoBancaRetirada: BancaDeOutraAnalise);
        await composicao.PrepararComposicaoAsync(processo, mantida);
        (Task<HttpResponseMessage> operacao, _) = await retificacao.ReterRetificacaoAsync(processo, vigente);
        await ConfirmarSemEsperaAsync(retificacao, composicao, processo, fase, mantida);
        operacao.IsCompleted.Should().BeFalse();
        retificacao.Retencao.Liberar();
        using HttpResponseMessage concluida = await operacao;
        concluida.StatusCode.Should().Be(HttpStatusCode.NoContent, await concluida.Content.ReadAsStringAsync());
    }

    private static async Task ConfirmarSemEsperaAsync(CenarioDaRetificacaoConcorrenteComAComposicao retificacao,
        CenarioDaComposicaoConcorrenteComARetirada composicao, Guid processo, Guid fase, Guid mantida)
    {
        composicao.Retencao.Armar(mantida);
        Task<HttpResponseMessage> confirmacao = composicao.ConfirmarAsync(processo, fase, mantida);
        int sessao = await composicao.Retencao.AguardarRetidaAsync();
        await retificacao.ConferirSemBloqueadoresAsync(sessao);
        composicao.Retencao.Liberar();
        using HttpResponseMessage confirmada = await confirmacao.WaitAsync(TimeSpan.FromSeconds(30));
        confirmada.StatusCode.Should().Be(HttpStatusCode.NoContent, await confirmada.Content.ReadAsStringAsync());
    }
}
