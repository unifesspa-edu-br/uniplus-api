namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;

public sealed class PortariaDeDesignacaoTests
{
    [Theory]
    [InlineData("  portaria   12/2026 ", "PORTARIA 12/2026")]
    [InlineData("a\tb\nc", "A B C")]
    [InlineData("ç 1", "Ç 1")]
    public void NormalizarNumero_EspacosECaixa_UnificaAForma(string entrada, string esperado) =>
        PortariaDeDesignacao.NormalizarNumero(entrada).Value.Should().Be(esperado);

    [Fact]
    public void NormalizarNumero_DuasGrafiasDoMesmoNumero_ResultamNaMesmaForma() =>
        PortariaDeDesignacao.NormalizarNumero("portaria  1").Value.Should().Be(PortariaDeDesignacao.NormalizarNumero(" PORTARIA 1").Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NormalizarNumero_Vazio_Recusa(string? numero) =>
        PortariaDeDesignacao.NormalizarNumero(numero).Error!.Code.Should().Be(PortariaErrorCodes.NumeroInvalido);

    [Fact]
    public void NormalizarNumero_ComSessentaCaracteres_Aceita() =>
        PortariaDeDesignacao.NormalizarNumero(new string('a', 60)).IsSuccess.Should().BeTrue();

    [Fact]
    public void NormalizarNumero_ComMaisDeSessentaCaracteres_Recusa() =>
        PortariaDeDesignacao.NormalizarNumero(new string('a', 61)).Error!.Code.Should().Be(PortariaErrorCodes.NumeroInvalido);

    [Fact]
    public void NormalizarNumero_ComCaractereNulo_Recusa() =>
        PortariaDeDesignacao.NormalizarNumero("12\0/2026").Error!.Code.Should().Be(PortariaErrorCodes.NumeroInvalido);

    [Fact]
    public void NormalizarNumero_LimiteContadoDepoisDaNormalizacao_AceitaEspacosExcedentes() =>
        PortariaDeDesignacao.NormalizarNumero("  " + new string('a', 60) + "   ").IsSuccess.Should().BeTrue();
}
