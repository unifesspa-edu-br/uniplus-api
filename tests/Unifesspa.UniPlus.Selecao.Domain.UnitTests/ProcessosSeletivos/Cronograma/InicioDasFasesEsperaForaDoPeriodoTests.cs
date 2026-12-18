namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// A espera pela conclusão da anterior só inicia a fase pelo período se terminou dentro do período que a versão publicada
/// declara; a unidade que perdeu o período prorroga a fase por retificação, e só então ela começa. O definitivo publicado
/// antes de a anterior começar não a conclui antes do início dela.
/// </summary>
public sealed class InicioDasFasesEsperaForaDoPeriodoTests
{
    private const string Resultado = "RESULTADO";

    private static DateTimeOffset Dia(int dias) => Abertura.AddDays(dias);

    [Fact(DisplayName = "A primeira fase com período encerrado antes da vigência conta como iniciada")]
    public void PrimeiraFase_PeriodoEncerradoAntesDaVigencia_IniciaSemEspera()
    {
        FaseDaVersaoPublicada fase = UmaFaseComPeriodo(Dia(0), Dia(1));
        InicioDasFases inicio = Inicio([VersaoComFases([fase], vigenteAPartirDe: Dia(2))], SemDados);

        inicio.PrimeirosDados(Dia(3)).Should().ContainSingle().Which.Instante.Should().Be(Dia(2));
        inicio.FasesIniciadas(Dia(3)).Should().Contain(fase.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A primeira fase com período encerrado começa no início do período")]
    public void PrimeiraFase_PeriodoEncerrado_IniciaNoInicioDoPeriodo()
    {
        FaseDaVersaoPublicada fase = UmaFaseComPeriodo(Dia(0), Dia(1));
        InicioDasFases inicio = Inicio([VersaoComFases([fase])], SemDados);

        inicio.PrimeirosDados(Dia(3)).Should().ContainSingle().Which.Instante.Should().Be(Dia(0));
    }

    [Fact(DisplayName = "A anterior que conclui depois do fim do período da seguinte não a inicia, nem muito tempo depois")]
    public void AnteriorConcluiDepoisDoFimDaSeguinte_ASeguinteNaoIniciaSemProrrogacao()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(1)).ComDefinitivos(Resultado);
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(2), Dia(5));
        InicioDasFases inicio = Inicio([VersaoComFases([anterior, seguinte])], ComDefinitivoDaAnteriorEm(anterior, 10));

        inicio.FasesIniciadas(Dia(10)).Should().Contain(anterior.TipoFaseOrigemId).And.NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(30)).Should().NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(30)).Should().NotContain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A retificação que prorroga o período da seguinte impedida pela anterior permite que ela comece")]
    public void AnteriorConcluiDepoisDoFimDaSeguinte_ProrrogacaoDoPeriodoIniciaASeguinte()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(1)).ComDefinitivos(Resultado);
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(2), Dia(5));
        FasesDaVersaoPublicada publicada = VersaoComFases([anterior, seguinte], substituidaEm: Dia(11));
        FasesDaVersaoPublicada prorrogada = VersaoComFases([anterior, ComPeriodo(seguinte, 2, 20)], vigenteAPartirDe: Dia(11));
        InicioDasFases inicio = Inicio([prorrogada, publicada], ComDefinitivoDaAnteriorEm(anterior, 10));

        inicio.FasesIniciadas(Dia(12)).Should().Contain(seguinte.TipoFaseOrigemId);
        inicio.FasesProdutoras(Dia(12)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A retificação que não prorroga o período da seguinte impedida pela anterior não a inicia")]
    public void AnteriorConcluiDepoisDoFimDaSeguinte_RetificacaoSemProrrogarNaoIniciaASeguinte()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(1)).ComDefinitivos(Resultado);
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(2), Dia(5));
        FasesDaVersaoPublicada publicada = VersaoComFases([anterior, seguinte], substituidaEm: Dia(11));
        FasesDaVersaoPublicada retificada = VersaoComFases([anterior, seguinte], vigenteAPartirDe: Dia(11));

        Inicio([retificada, publicada], ComDefinitivoDaAnteriorEm(anterior, 10)).FasesIniciadas(Dia(30)).Should().NotContain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A anterior que conclui no último instante do período da seguinte ainda a inicia")]
    public void AnteriorConcluiNoFimDoPeriodoDaSeguinte_AindaIniciaASeguinte()
    {
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(0), Dia(1)).ComDefinitivos(Resultado);
        FaseDaVersaoPublicada seguinte = UmaFaseComPeriodo(Dia(2), Dia(5));

        Inicio([VersaoComFases([anterior, seguinte])], ComDefinitivoDaAnteriorEm(anterior, 5)).FasesIniciadas(Dia(5)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "O definitivo da anterior publicado antes de ela começar não deixa a seguinte começar antes do início efetivo da anterior")]
    public void DefinitivoAntecipado_NaoAntecipaAConclusaoDaAnterior()
    {
        FaseDaVersaoPublicada primeira = UmaFaseComPeriodo(Dia(0), Dia(3)).ComDefinitivos("RESULTADO_DA_PRIMEIRA");
        FaseDaVersaoPublicada anterior = UmaFaseComPeriodo(Dia(4), Dia(15)).ComDefinitivos(Resultado);
        FaseDaVersaoPublicada seguinte = UmaFase();
        InicioDasFases inicio = Inicio([VersaoComFases([primeira, anterior, seguinte])], ComDefinitivoAntecipado(primeira, anterior, seguinte.TipoFaseOrigemId));

        inicio.FasesIniciadas(Dia(10)).Should().Contain(anterior.TipoFaseOrigemId).And.NotContain(seguinte.TipoFaseOrigemId);
        inicio.FasesIniciadas(Dia(11)).Should().Contain(seguinte.TipoFaseOrigemId);
    }

    private static FaseDaVersaoPublicada ComPeriodo(FaseDaVersaoPublicada fase, int inicio, int fim) =>
        fase with { Periodo = new JanelaDeTempo(Dia(inicio), Dia(fim)) };

    private static DadosDoInicioDasFases ComDefinitivoDaAnteriorEm(FaseDaVersaoPublicada anterior, int dia) =>
        SemDados with { Atos = [PublicacaoDoDefinitivo(anterior, Resultado, Dia(dia))] };

    // A anterior só começa no dia 10, quando a primeira publica o definitivo, mas o definitivo dela saiu no dia 5; a seguinte
    // teve um ato no dia 7, antes do início da anterior, e outro no dia 11.
    private static DadosDoInicioDasFases ComDefinitivoAntecipado(FaseDaVersaoPublicada primeira, FaseDaVersaoPublicada anterior, Guid origemDaSeguinte) =>
        SemDados with
        {
            Atos =
            [
                PublicacaoDoDefinitivo(primeira, "RESULTADO_DA_PRIMEIRA", Dia(10)),
                PublicacaoDoDefinitivo(anterior, Resultado, Dia(5)),
                AtoDaFase(origemDaSeguinte, Dia(7)),
                AtoDaFase(origemDaSeguinte, Dia(11)),
            ],
        };
}
