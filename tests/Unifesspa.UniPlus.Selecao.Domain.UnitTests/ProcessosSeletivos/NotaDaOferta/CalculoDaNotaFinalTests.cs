namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.NotaDaOferta;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.NotaDaOferta;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CalculoDaNotaFinalTests
{
    private static readonly PrecisaoDaNotaDoEdital DuasCasas = new(RegraDeArredondamentoDaNota.Truncar, 2);

    [Theory(DisplayName = "Com o fator 1,15 e duas casas, a nota final é cortada sem arredondar")]
    [InlineData("869.56", "999.99")]
    [InlineData("869.57", "1000.00")]
    [InlineData("869.60", "1000.04")]
    [InlineData("800", "920.00")]
    [InlineData("720", "828.00")]
    [InlineData("740", "851.00")]
    [InlineData("775", "891.25")]
    [InlineData("850", "977.50")]
    [InlineData("900", "1035.00")]
    [InlineData("780", "897.00")]
    [InlineData("770", "885.50")]
    [InlineData("790", "908.50")]
    [InlineData("800.019", "920.02")]
    [InlineData("800.020", "920.02")]
    public void Calcular_ComAcrescimo_CortaAoFimDaConta(string media, string esperada)
    {
        NotaFinalDaOferta nota = CalculoDaNotaFinal.Calcular(Media(media), DuasCasas, AcrescimoDeTeste.Com(1.15m));

        nota.Valor.Should().Be(Decimal(esperada));
        nota.AcrescimoAplicado.Should().BeTrue();
    }

    [Theory(DisplayName = "Sem direito ao acréscimo, a nota final é a média cortada na mesma precisão")]
    [InlineData("800.019", "800.01")]
    [InlineData("800.020", "800.02")]
    [InlineData("1000", "1000.00")]
    public void Calcular_SemAcrescimo_CortaAMedia(string media, string esperada) =>
        CalculoDaNotaFinal.Calcular(Media(media), DuasCasas, null)
            .Should().Be(new NotaFinalDaOferta(Decimal(esperada), Decimal(esperada), AcrescimoAplicado: false));

    [Fact(DisplayName = "A nota sem o acréscimo acompanha a nota final de quem o recebe")]
    public void Calcular_ComAcrescimo_InformaTambemANotaSemEle() =>
        CalculoDaNotaFinal.Calcular(Media("800.019"), DuasCasas, AcrescimoDeTeste.Com(1.15m))
            .Should().Be(new NotaFinalDaOferta(920.02m, 800.01m, AcrescimoAplicado: true));

    [Fact(DisplayName = "O fator multiplica a soma ponderada antes da única divisão")]
    public void Calcular_MediaComDizima_NaoPerdeUmCentesimo()
    {
        decimal[] pesos = [5m, 5m, 5m, 4m, 4m];
        decimal[] notas = [600m, 600m, 599m, 601m, 602m];
        MediaPonderada media = new(pesos.Zip(notas, static (peso, nota) => peso * nota).Sum(), pesos.Sum());

        CalculoDaNotaFinal.Calcular(media, DuasCasas, AcrescimoDeTeste.Com(1.15m)).Valor.Should().Be(690.35m);
    }

    [Fact(DisplayName = "O fator e a precisão vêm do processo")]
    public void Calcular_OutroFatorEOutraPrecisao_UsaOsDeclarados()
    {
        PrecisaoDaNotaDoEdital tresCasas = new(RegraDeArredondamentoDaNota.Truncar, 3);

        CalculoDaNotaFinal.Calcular(Media("700.0019"), tresCasas, AcrescimoDeTeste.Com(1.20m))
            .Should().Be(new NotaFinalDaOferta(840.002m, 700.001m, AcrescimoAplicado: true));
    }

    [Fact(DisplayName = "O método de corte vem do processo")]
    public void Calcular_ArredondamentoDeclarado_ArredondaAPartirDeCinco()
    {
        PrecisaoDaNotaDoEdital arredonda = new(RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, 2);

        CalculoDaNotaFinal.Calcular(Media("869.57"), arredonda, AcrescimoDeTeste.Com(1.15m)).Valor.Should().Be(1000.01m);
    }

    [Fact(DisplayName = "O acréscimo com teto declarado não tem cálculo")]
    public void Calcular_TetoDeclarado_LancaExcecao()
    {
        ConfiguracaoDoFada comTeto = AcrescimoDeTeste.Com(1.15m, teto: 1.5m);
        Action calcular = () => CalculoDaNotaFinal.Calcular(Media("800"), DuasCasas, comTeto);

        CalculoDaNotaFinal.PossuiPara(comTeto).Should().BeFalse();
        calcular.Should().Throw<InvalidOperationException>().WithMessage("*com teto*").And.Message.Should().NotContain("800");
    }

    [Fact(DisplayName = "A versão da regra sem função não tem cálculo")]
    public void Calcular_VersaoSemFuncao_LancaExcecao()
    {
        ConfiguracaoDoFada outraVersao = AcrescimoDeTeste.Com(1.15m, versao: "v9");
        Action calcular = () => CalculoDaNotaFinal.Calcular(Media("800"), DuasCasas, outraVersao);

        CalculoDaNotaFinal.PossuiPara(outraVersao).Should().BeFalse();
        calcular.Should().Throw<InvalidOperationException>().WithMessage("*v9, sem teto*");
    }

    [Fact]
    public void PossuiPara_RegraDoCatalogoSemTeto_TemCalculo() =>
        CalculoDaNotaFinal.PossuiPara(AcrescimoDeTeste.Com(1.15m)).Should().BeTrue();

    private static MediaPonderada Media(string valor) => new(Decimal(valor), 1m);

    private static decimal Decimal(string valor) => decimal.Parse(valor, CultureInfo.InvariantCulture);
}
