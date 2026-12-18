namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A definição única de fase concluída: a que não começou não conclui; a sem definitivo conclui no primeiro instante depois do
/// fim do período, que ainda corre no instante do fim, e nunca antes de começar; a com definitivos conclui no instante do último.
/// </summary>
public sealed class ConclusaoDaFaseTests
{
    private static readonly JanelaDeTempo Periodo = new(Abertura, Abertura.AddDays(5));

    [Fact(DisplayName = "A fase que não começou não conclui, nem passado o fim do período nem com os definitivos publicados")]
    public void FaseQueNaoComecou_NaoConclui()
    {
        ConclusaoDaFase.Instante(null, Periodo, []).Should().BeNull();
        ConclusaoDaFase.Instante(null, Periodo, [Abertura.AddDays(1)]).Should().BeNull();
    }

    [Fact(DisplayName = "A fase sem definitivo conclui no primeiro instante depois do fim, e no instante do fim o período ainda corre")]
    public void FaseSemDefinitivo_ConcluiDepoisDoFim()
    {
        DateTimeOffset fim = Abertura.AddDays(5);

        ConclusaoDaFase.Instante(Abertura, Periodo, []).Should().Be(fim.AddTicks(1));
        ConclusaoDaFase.Instante(Abertura, Periodo, []).Should().BeAfter(fim);
    }

    [Fact(DisplayName = "A fase sem definitivo que começou depois do fim do período conclui quando começou")]
    public void FaseSemDefinitivo_ComecouDepoisDoFim_ConcluiQuandoComecou()
    {
        DateTimeOffset comecou = Abertura.AddDays(8);

        ConclusaoDaFase.Instante(comecou, Periodo, []).Should().Be(comecou);
    }

    [Fact(DisplayName = "O período sem fim não conclui a fase sem definitivo")]
    public void FaseSemDefinitivo_PeriodoSemFim_NaoConclui()
    {
        ConclusaoDaFase.Instante(Abertura, new JanelaDeTempo(Abertura, null), []).Should().BeNull();
    }

    [Fact(DisplayName = "A fase com definitivos conclui no instante do último, e nenhum definitivo pendente a conclui")]
    public void FaseComDefinitivos_ConcluiNoUltimo()
    {
        ConclusaoDaFase.Instante(Abertura, Periodo, [Abertura.AddDays(2), Abertura.AddDays(4)]).Should().Be(Abertura.AddDays(4));
        ConclusaoDaFase.Instante(Abertura, Periodo, [Abertura.AddDays(4), Abertura.AddDays(2)]).Should().Be(Abertura.AddDays(4));
        ConclusaoDaFase.Instante(Abertura, Periodo, [Abertura.AddDays(2), null]).Should().BeNull();
    }

    [Fact(DisplayName = "O fim do período não conclui a fase que declara definitivo")]
    public void FaseComDefinitivo_PassadoOFim_NaoConcluiSemOPublicado()
    {
        ConclusaoDaFase.Instante(Abertura, Periodo, [null]).Should().BeNull();
    }

    [Fact(DisplayName = "O definitivo publicado antes de a fase começar não a conclui antes do início: ela conclui quando começou")]
    public void FaseComDefinitivoPublicadoAntesDeComecar_ConcluiQuandoComecou()
    {
        DateTimeOffset comecou = Abertura.AddDays(10);

        ConclusaoDaFase.Instante(comecou, Periodo, [Abertura.AddDays(5)]).Should().Be(comecou);
        ConclusaoDaFase.Instante(comecou, Periodo, [Abertura.AddDays(5), Abertura.AddDays(12)]).Should().Be(Abertura.AddDays(12));
        ConclusaoDaFase.Instante(comecou, Periodo, [Abertura.AddDays(5), null]).Should().BeNull();
    }
}
