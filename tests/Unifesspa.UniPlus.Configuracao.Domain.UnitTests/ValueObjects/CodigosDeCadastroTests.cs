namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

public sealed class CodigosDeCadastroTests
{
    [Theory]
    [InlineData("A")]
    [InlineData("FASE2")]
    [InlineData("LEI_12711")]
    public void EhValido_CodigosValidos_Aceita(string codigo)
    {
        CodigoFase.EhValido(codigo).Should().BeTrue();
        CodigoDadoCandidato.EhValido(codigo).Should().BeTrue();
        CodigoOfertaCurso.EhValido(codigo).Should().BeTrue();
        CodigoTipoDocumento.EhValido(codigo).Should().BeTrue();
    }

    [Fact]
    public void EhValido_CodigoDoDado_RespeitaLimiteDeCinquenta()
    {
        CodigoDadoCandidato.EhValido(new string('A', 50)).Should().BeTrue();
        CodigoDadoCandidato.EhValido(new string('A', 51)).Should().BeFalse();
    }

    [Fact]
    public void Criar_CodigoDoTipoDeDocumento_RespeitaLimiteDeCinquenta()
    {
        CodigoTipoDocumento.Criar(new string('A', 50)).IsSuccess.Should().BeTrue();
        CodigoTipoDocumento.Criar(new string('A', 51)).IsFailure.Should().BeTrue();
    }

    [Theory]
    [InlineData(" X ")]
    [InlineData("A__B")]
    [InlineData("A_")]
    [InlineData("1X")]
    public void EhValido_CodigosInvalidos_Recusa(string codigo)
    {
        CodigoFase.EhValido(codigo).Should().BeFalse();
        CodigoDadoCandidato.EhValido(codigo).Should().BeFalse();
        CodigoOfertaCurso.EhValido(codigo).Should().BeFalse();
        CodigoTipoDocumento.EhValido(codigo).Should().BeFalse();
    }
}
