namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static FaseDaRetificacaoDeTeste;

/// <summary>
/// A fase sem término vale como a que termina depois de qualquer data, dos dois lados, sempre contra a versão em vigor: retirar o
/// término prorroga sem data, e pôr término onde não havia antecipa. As regras de antecipação, de prorrogação com fase posterior
/// iniciada e de isenção valem para os dois sentidos.
/// </summary>
public sealed class FimAusenteNaRetificacaoTests
{
    private static readonly DateTimeOffset Passado = Instante.AddDays(-20);

    private static IReadOnlyList<FieldError> Conferir(FaseCronograma[] fasesDaBase, FaseCronograma[] fasesNovas, FasesIniciadas iniciadas) =>
        ConferenciaDosPrazosDaRetificacao.Conferir(fasesNovas, [], new AndamentoDasFases(fasesDaBase, [], Fatos(iniciadas)));

    private static IEnumerable<(string? Campo, string Codigo)> Recusas(IReadOnlyList<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));

    // A fase que a configuração admite sem término é a de data definida na execução.
    private static FaseCronograma NaExecucao(string codigo, DateTimeOffset? fim, bool coletaInscricao = false, bool coletaIsencao = false) =>
        ComJanela(SemDataFinal(1, codigo, Passado, coletaInscricao, coletaIsencao), Passado, fim);

    private static FaseCronograma SemFim(FaseCronograma fase) => ComJanela(fase, fase.Inicio, null);

    [Fact(DisplayName = "Em duas retificações, retirar o término da fase em andamento passa, e pôr depois um término anterior ao publicado é recusado")]
    public void RetirarOTerminoEDepoisPorUmAnterior_SegundaERecusada()
    {
        FaseCronograma publicada = NaExecucao("PROVA", Instante.AddDays(10));
        FaseCronograma semFim = SemFim(publicada);

        Conferir([publicada], [semFim], Iniciadas(publicada)).Should().BeEmpty("retirar o término prorroga sem data");
        Recusas(Conferir([semFim], [ComJanela(semFim, semFim.Inicio, Instante.AddDays(5))], Iniciadas(semFim))).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.TerminoDeFaseEmAndamentoAntecipado));
    }

    [Fact(DisplayName = "Pôr término nas inscrições que não tinham é antecipar, e é recusado")]
    public void InscricaoSemTermino_PorTermino_EAntecipacao()
    {
        FaseCronograma semFim = NaExecucao("INSCRICAO", null, coletaInscricao: true);

        Recusas(Conferir([semFim], [ComJanela(semFim, semFim.Inicio, Instante.AddDays(30))], Iniciadas(semFim))).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.TerminoDaInscricaoAntecipado));
    }

    [Fact(DisplayName = "Retirar o término da fase sem definitivo que já concluiu, com fase posterior iniciada, é prorrogar e é recusado")]
    public void RetirarOTerminoDaFaseConcluidaComFasePosteriorIniciada_Recusa()
    {
        FaseCronograma prova = NaExecucao("PROVA", Instante.AddDays(-1));
        FaseCronograma seguinte = Fase(2, "RESULTADO");

        Recusas(Conferir([prova, seguinte], [SemFim(prova), seguinte], Iniciadas(prova, seguinte))).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.ProrrogacaoComFasePosteriorIniciada));
    }

    [Fact(DisplayName = "Retirar o término do período de isenção encerrado é recusado como reabertura")]
    public void RetirarOTerminoDaIsencaoEncerrada_Recusa()
    {
        FaseCronograma isencao = NaExecucao("ISENCAO", Instante.AddDays(-1), coletaIsencao: true);

        Recusas(Conferir([isencao], [SemFim(isencao)], Iniciadas(isencao))).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.PeriodoDeIsencaoEncerradoReaberto));
    }

    [Fact(DisplayName = "Acrescentar término ao período de isenção publicado sem término é recusado como redução, e mantê-lo sem término passa")]
    public void AcrescentarTerminoAIsencaoSemTermino_Recusa()
    {
        FaseCronograma isencao = NaExecucao("ISENCAO", null, coletaIsencao: true);

        Recusas(Conferir([isencao], [ComJanela(isencao, isencao.Inicio, Instante.AddDays(30))], Iniciadas(isencao))).Should().Equal(
            ("fases[0].fim", RetificacaoErrorCodes.PeriodoDeIsencaoReduzido));
        Conferir([isencao], [isencao], Iniciadas(isencao)).Should().BeEmpty();
    }
}
