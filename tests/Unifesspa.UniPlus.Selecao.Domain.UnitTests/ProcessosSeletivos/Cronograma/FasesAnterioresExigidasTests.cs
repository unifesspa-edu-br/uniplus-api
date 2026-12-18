namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma.VersoesPublicadasDeTeste;

/// <summary>
/// As fases de que uma fase espera a conclusão no cronograma de uma versão publicada: as do momento anterior na ordem
/// declarada, menos as que têm o período coincidindo em parte com o dela.
/// </summary>
public sealed class FasesAnterioresExigidasTests
{
    private static FaseDaVersaoPublicada Na(int ordem, FaseDaVersaoPublicada fase, bool marca = false) =>
        fase with { Posicao = new PosicaoDaFaseNoCronograma(ordem, marca) };

    private static FasesDaVersaoPublicada Versao(params FaseDaVersaoPublicada[] fases) =>
        new(Guid.CreateVersion7(), Vigencia, null, fases);

    [Fact(DisplayName = "A ordem que vale é a declarada na fase, e não a posição dela na lista")]
    public void OrdemDeclarada_NaoAPosicaoNaLista()
    {
        FaseDaVersaoPublicada terceira = Na(30, UmaFaseComPeriodo(Dia(20), Dia(25)));
        FaseDaVersaoPublicada primeira = Na(10, UmaFaseComPeriodo(Dia(0), Dia(5)));
        FaseDaVersaoPublicada segunda = Na(20, UmaFaseComPeriodo(Dia(10), Dia(15)));
        FasesDaVersaoPublicada versao = Versao(terceira, primeira, segunda);

        versao.FasesAnterioresExigidas(terceira.TipoFaseOrigemId).Should().Equal(segunda.TipoFaseOrigemId);
        versao.FasesAnterioresExigidas(segunda.TipoFaseOrigemId).Should().Equal(primeira.TipoFaseOrigemId);
        versao.FasesAnterioresExigidas(primeira.TipoFaseOrigemId).Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase marcada no mesmo momento da anterior espera o mesmo grupo que a anterior espera")]
    public void FaseMarcada_EsperaOMesmoGrupoDaAnterior()
    {
        FaseDaVersaoPublicada primeira = Na(1, UmaFaseComPeriodo(Dia(0), Dia(5)));
        FaseDaVersaoPublicada segunda = Na(2, UmaFaseComPeriodo(Dia(10), Dia(15)));
        FaseDaVersaoPublicada juntaComASegunda = Na(3, UmaFaseComPeriodo(Dia(10), Dia(16)), marca: true);
        FaseDaVersaoPublicada quarta = Na(4, UmaFaseComPeriodo(Dia(20), Dia(25)));
        FasesDaVersaoPublicada versao = Versao(primeira, segunda, juntaComASegunda, quarta);

        versao.FasesAnterioresExigidas(segunda.TipoFaseOrigemId).Should().Equal(primeira.TipoFaseOrigemId);
        versao.FasesAnterioresExigidas(juntaComASegunda.TipoFaseOrigemId).Should().Equal(primeira.TipoFaseOrigemId);
        versao.FasesAnterioresExigidas(quarta.TipoFaseOrigemId).Should().BeEquivalentTo([segunda.TipoFaseOrigemId, juntaComASegunda.TipoFaseOrigemId]);
    }

    [Fact(DisplayName = "A anterior cujo período coincide em parte com o da fase não é exigida, e a que só encosta no início é")]
    public void PeriodoCoincidente_DispensaAEspera_SoEncostarNao()
    {
        FaseDaVersaoPublicada primeira = Na(1, UmaFaseComPeriodo(Dia(0), Dia(10)));
        FaseDaVersaoPublicada sobreposta = Na(2, UmaFaseComPeriodo(Dia(9), Dia(20)));
        FaseDaVersaoPublicada soEncosta = Na(3, UmaFaseComPeriodo(Dia(20), Dia(30)));
        FasesDaVersaoPublicada versao = Versao(primeira, sobreposta, soEncosta);

        versao.FasesAnterioresExigidas(sobreposta.TipoFaseOrigemId).Should().BeEmpty();
        versao.FasesAnterioresExigidas(soEncosta.TipoFaseOrigemId).Should().Equal(sobreposta.TipoFaseOrigemId);
    }

    [Fact(DisplayName = "A fase que não está na versão não tem anterior exigida")]
    public void FaseForaDaVersao_SemAnteriorExigida()
    {
        FasesDaVersaoPublicada versao = Versao(Na(1, UmaFaseComPeriodo(Dia(0), Dia(5))));

        versao.FasesAnterioresExigidas(Guid.CreateVersion7()).Should().BeEmpty();
    }

    private static DateTimeOffset Dia(int dias) => Abertura.AddDays(dias);
}
