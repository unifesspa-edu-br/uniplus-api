namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CorteDaNotaTests
{
    [Fact]
    public void NaPrecisao_ComDizimaERegraTruncar_DescartaCasasExcedentes()
    {
        CorteDaNota.NaPrecisao(new MediaPonderada(13807m, 23m), RegraDeArredondamentoDaNota.Truncar, 4).Should().Be(600.3043m);
    }

    [Theory]
    [InlineData(1.00005, 1.0000)]
    [InlineData(1.000049, 1.0000)]
    public void NaPrecisao_ComRegraTruncar_DescartaCasasExcedentes(decimal soma, decimal esperado)
    {
        CorteDaNota.NaPrecisao(new MediaPonderada(soma, 1m), RegraDeArredondamentoDaNota.Truncar, 4).Should().Be(esperado);
    }

    [Theory]
    [InlineData(1.00005, 1.0001)]
    [InlineData(1.000049, 1.0000)]
    public void NaPrecisao_ComRegraArredondarAPartirDeCinco_ArredondaConformeProximaCasa(decimal soma, decimal esperado)
    {
        CorteDaNota.NaPrecisao(new MediaPonderada(soma, 1m), RegraDeArredondamentoDaNota.ArredondarAPartirDeCinco, 4).Should().Be(esperado);
    }

    [Fact]
    public void NaPrecisao_ComZeroCasas_CortaNaParteInteira()
    {
        CorteDaNota.NaPrecisao(new MediaPonderada(1.9m, 1m), RegraDeArredondamentoDaNota.Truncar, 0).Should().Be(1m);
    }

    [Fact]
    public void NaPrecisao_ComFator_AOrdemDaContaAlteraOResultado()
    {
        decimal quocientePrimeiro = 13807m / 23m * 1.15m;
        decimal produtoPrimeiro = 1.15m * 13807m / 23m;
        produtoPrimeiro.Should().Be(690.35m);
        quocientePrimeiro.Should().NotBe(produtoPrimeiro);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void NaPrecisao_ComCasasForaDoLimite_LancaExcecao(int casas)
    {
        Action acao = () => CorteDaNota.NaPrecisao(new MediaPonderada(1m, 1m), RegraDeArredondamentoDaNota.Truncar, casas);
        acao.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NaPrecisao_ComRegraDesconhecida_LancaExcecao()
    {
        Action acao = () => CorteDaNota.NaPrecisao(new MediaPonderada(1m, 1m), (RegraDeArredondamentoDaNota)999, 4);
        acao.Should().Throw<ArgumentOutOfRangeException>();
    }
}
