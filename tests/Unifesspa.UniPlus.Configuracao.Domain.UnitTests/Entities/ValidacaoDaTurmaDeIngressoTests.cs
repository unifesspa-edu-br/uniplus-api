namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ValidacaoDaTurmaDeIngressoTests
{
    private static DeclaracaoDaTurmaDeIngresso Valida() => new(1, "Turma", 2027, 1, 10, "curriculo");

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void Validar_NumeroForaDoIntervalo_Recusa(int numero) =>
        OfertaCurso.ValidarTurma(Valida() with { Numero = numero }).Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.NumeroForaDoIntervalo);

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void Validar_AnoForaDoIntervalo_Recusa(int ano) =>
        OfertaCurso.ValidarTurma(Valida() with { AnoDeIngresso = ano }).Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.AnoDeIngressoInvalido);

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Validar_PeriodoForaDoIntervalo_Recusa(int periodo) =>
        OfertaCurso.ValidarTurma(Valida() with { PeriodoDeIngresso = periodo }).Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.PeriodoForaDoCalendario);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validar_VagasNaoPositivas_Recusa(int vagas) =>
        OfertaCurso.ValidarTurma(Valida() with { TotalDeVagas = vagas }).Error!.Code.Should().Be(TurmaDeIngressoErrorCodes.TotalDeVagasInvalido);

    [Theory]
    [InlineData(1, 2000, 1)]
    [InlineData(99, 2100, 4)]
    public void Validar_ExtremosInclusivos_Aceita(int numero, int ano, int periodo) =>
        OfertaCurso.ValidarTurma(Valida() with { Numero = numero, AnoDeIngresso = ano, PeriodoDeIngresso = periodo }).IsSuccess.Should().BeTrue();

    [Fact]
    public void Validar_TextosAcimaDoLimite_RecusaAmbosEmOrdem()
    {
        DeclaracaoDaTurmaDeIngresso declaracao = Valida() with { Nome = new string('a', 201), IdentificadorDoCurriculoNoSistemaAcademico = new string('b', 51) };

        Result resultado = OfertaCurso.ValidarTurma(declaracao);

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(TurmaDeIngressoErrorCodes.NomeTamanho, TurmaDeIngressoErrorCodes.CurriculoInvalido);
    }

    [Fact]
    public void Validar_TextosNoLimiteComEspacos_AceitaAposTrim()
    {
        DeclaracaoDaTurmaDeIngresso declaracao = Valida() with { Nome = $" {new string('a', 200)} ", IdentificadorDoCurriculoNoSistemaAcademico = $" {new string('b', 50)} " };

        Result resultado = OfertaCurso.ValidarTurma(declaracao);

        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Validar_TextosEmBranco_RecusaObrigatorios()
    {
        DeclaracaoDaTurmaDeIngresso declaracao = Valida() with { Nome = "  ", IdentificadorDoCurriculoNoSistemaAcademico = "  " };

        Result resultado = OfertaCurso.ValidarTurma(declaracao);

        resultado.Errors.Select(e => e.Field).Should().Equal("nome", "identificadorDoCurriculoNoSistemaAcademico");
        resultado.Errors.Select(e => e.Error.Code).Should().OnlyContain(c => c == CodigosDeValidacao.Obrigatorio);
    }
}
