namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDoPrazoEmEncerramentoNaConferencia;

public sealed class PrazoEmEncerramentoNaConferenciaDasCondicoesDaRetificacaoTests
{
    [Fact(DisplayName = "Prorrogar a fase do formulário com prazo em encerramento soma a recusa da fase posterior iniciada, a do prazo em encerramento no mesmo campo e a do ciclo novo, nessa ordem")]
    public async Task ProrrogacaoDoPrazoEmEncerramento_SomaAsRecusasNaOrdem()
    {
        CenarioDoPrazoEmEncerramentoNaConferencia cenario = ComPrazoVencidoAEncerrar(diasAMaisNoTermino: 5);

        CondicoesConferidas condicoes = await cenario.ConferirComCicloNovoDeItemInexistenteAsync();

        condicoes.Prazos.Concat(condicoes.CiclosNovos).Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.ProrrogacaoComFasePosteriorIniciada),
            ("fases[0].fim", RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento),
            ("ciclosNovos[0]", RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto));
    }

    [Fact(DisplayName = "A retificação que mantém o fim pendente do formulário não é recusada pelo prazo em encerramento")]
    public async Task FimIgualAoPendente_NaoRecusaPeloPrazoEmEncerramento()
    {
        CenarioDoPrazoEmEncerramentoNaConferencia cenario = ComPrazoVencidoAEncerrar(diasAMaisNoTermino: 0);

        CondicoesConferidas condicoes = await cenario.ConferirComCicloNovoDeItemInexistenteAsync();

        condicoes.Prazos.Should().NotContain(static recusa => recusa.Error.Code == RetificacaoErrorCodes.PrazoVencidoAindaEmEncerramento);
    }
}
