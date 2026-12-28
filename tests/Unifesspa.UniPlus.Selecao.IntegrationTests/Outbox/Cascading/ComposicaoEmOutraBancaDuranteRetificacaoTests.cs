namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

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
        (_, Guid processo, Guid fase, Guid mantida, Guid retirada, JsonObject vigente, _) = await new CenarioDeProcessoComDuasBancas(fixture)
            .PublicarComDuasBancasAsync(nameof(Confirmar_RetificacaoRetidaEmOutraBanca_ConcluiSemBloqueio), retificacao.Cliente,
                tipoBancaRetirada: BancaDeOutraAnalise);
        await composicao.PrepararComposicaoAsync(processo, mantida);
        await CadastrarPortariaQueMudaAsync(processo, mantida, retirada);
        (Task<HttpResponseMessage> operacao, _) = await retificacao.ReterRetificacaoAsync(processo, vigente);
        await ConfirmarSemEsperaAsync(retificacao, composicao, processo, fase, mantida);
        operacao.IsCompleted.Should().BeFalse();
        retificacao.Retencao.Liberar();
        using HttpResponseMessage concluida = await operacao;
        concluida.StatusCode.Should().Be(HttpStatusCode.NoContent, await concluida.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Confirmar_RetificacaoMudandoAPortariaDasLinhas_EsperaAteElaConcluir()
    {
        await using CenarioDaRetificacaoConcorrenteComAComposicao retificacao = new(fixture);
        await using CenarioDaComposicaoConcorrenteComARetirada composicao = new(fixture);
        (_, Guid processo, Guid fase, Guid mantida, Guid retirada, JsonObject vigente, _) = await new CenarioDeProcessoComDuasBancas(fixture)
            .PublicarComDuasBancasAsync(nameof(Confirmar_RetificacaoMudandoAPortariaDasLinhas_EsperaAteElaConcluir), retificacao.Cliente,
                tipoBancaRetirada: BancaDeOutraAnalise);
        await composicao.PrepararComposicaoAsync(processo, mantida, retirada);
        (Task<HttpResponseMessage> operacao, int sessao) = await retificacao.ReterRetificacaoAsync(processo, vigente);
        Task<HttpResponseMessage> confirmacao = composicao.ConfirmarAsync(processo, fase, mantida);
        await retificacao.AguardarEsperaPelaPortariaAsync(sessao);
        confirmacao.IsCompleted.Should().BeFalse();
        retificacao.Retencao.Liberar();
        using HttpResponseMessage concluida = await operacao;
        using HttpResponseMessage confirmada = await confirmacao.WaitAsync(TimeSpan.FromSeconds(30));
        concluida.StatusCode.Should().Be(HttpStatusCode.NoContent, await concluida.Content.ReadAsStringAsync());
        confirmada.StatusCode.Should().Be(HttpStatusCode.NoContent, await confirmada.Content.ReadAsStringAsync());
    }

    // Vale pelas duas análises e não entra em linha alguma: a retificação a trava, e a confirmação não passa por ela.
    private Task CadastrarPortariaQueMudaAsync(Guid processo, Guid mantida, Guid retirada) =>
        EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services,
            async contexto => { await PortariasNoBancoDeTeste.CadastrarAsync(contexto, processo, "PORTARIA 3861/2026", mantida, retirada); });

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
