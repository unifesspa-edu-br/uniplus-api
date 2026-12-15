namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class PortariaDeDesignacaoTests
{
    private static readonly Guid Processo = Guid.NewGuid();

    [Fact]
    public void Criar_NumeroValido_GuardaOProcessoEONumeroNormalizado()
    {
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(Processo, "Portaria 12/2026").Value!;
        portaria.ProcessoSeletivoId.Should().Be(Processo);
        portaria.Numero.Should().Be("PORTARIA 12/2026");
    }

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
    public void Criar_NumeroVazio_RecusaComPortariaInvalida(string? numero) =>
        PortariaDeDesignacao.Criar(Processo, numero).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PortariaInvalida);

    [Fact]
    public void NormalizarNumero_ComSessentaCaracteres_Aceita() =>
        PortariaDeDesignacao.NormalizarNumero(new string('a', 60)).IsSuccess.Should().BeTrue();

    [Fact]
    public void NormalizarNumero_ComMaisDeSessentaCaracteres_Recusa() =>
        PortariaDeDesignacao.NormalizarNumero(new string('a', 61)).Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PortariaInvalida);

    [Fact]
    public void NormalizarNumero_ComCaractereNulo_Recusa() =>
        PortariaDeDesignacao.NormalizarNumero("12\0/2026").Error!.Code.Should().Be(ComposicaoDaBancaErrorCodes.PortariaInvalida);

    [Fact]
    public void NormalizarNumero_LimiteContadoDepoisDaNormalizacao_AceitaEspacosExcedentes() =>
        PortariaDeDesignacao.NormalizarNumero("  " + new string('a', 60) + "   ").IsSuccess.Should().BeTrue();

    [Fact]
    public void Criar_ProcessoVazio_Falha() =>
        FluentActions.Invoking(() => PortariaDeDesignacao.Criar(Guid.Empty, "1")).Should().Throw<ArgumentOutOfRangeException>();
}
