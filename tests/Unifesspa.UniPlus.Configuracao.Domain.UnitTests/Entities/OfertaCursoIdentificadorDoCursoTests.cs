namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.MontagemDaOfertaDeCurso;

public sealed class OfertaCursoIdentificadorDoCursoTests
{
    [Fact(DisplayName = "O identificador do curso no sistema acadêmico é guardado como informado, sem espaços nas pontas")]
    public void Criar_IdentificadorInformado_Guarda()
    {
        OfertaCurso oferta = Criar(d => d with { IdentificadorDoCursoNoSistemaAcademico = "  2876500  " }).Value!;

        oferta.IdentificadorDoCursoNoSistemaAcademico.Should().Be("2876500");
        oferta.CodigoNoSistemaAcademico.Should().Be("ENG-01");
    }

    [Theory(DisplayName = "Identificador ausente, vazio ou em branco vira nulo e é aceito")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Criar_IdentificadorVazio_ViraNulo(string? valor)
    {
        Result<OfertaCurso> resultado = Criar(d => d with { IdentificadorDoCursoNoSistemaAcademico = valor });

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.IdentificadorDoCursoNoSistemaAcademico.Should().BeNull();
    }

    [Fact(DisplayName = "Identificador com 50 caracteres é aceito e com 51 é recusado no próprio campo")]
    public void Criar_IdentificadorNoLimiteEAcima()
    {
        Criar(d => d with { IdentificadorDoCursoNoSistemaAcademico = new string('9', 50) }).IsSuccess.Should().BeTrue();

        Result<OfertaCurso> recusada = Criar(d => d with { IdentificadorDoCursoNoSistemaAcademico = new string('9', 51) });

        recusada.Errors.Should().ContainSingle().Which.Should().Match<FieldError>(
            erro => erro.Field == "identificadorDoCursoNoSistemaAcademico" && erro.Error.Code == OfertaCursoErrorCodes.IdentificadorDoCursoTamanho);
    }

    [Fact(DisplayName = "A recusa do identificador vem logo depois da recusa do código no sistema acadêmico")]
    public void Criar_RecusasDoCodigoEDoIdentificador_NaOrdem()
    {
        Result<OfertaCurso> resultado = Criar(d => d with { CodigoNoSistemaAcademico = new string('S', 31), IdentificadorDoCursoNoSistemaAcademico = new string('9', 51), BaseLegal = new string('B', 501) });

        resultado.Errors.Select(static erro => erro.Field).Should().Equal("codigoNoSistemaAcademico", "identificadorDoCursoNoSistemaAcademico", "baseLegal");
    }

    [Fact(DisplayName = "Atualizar substitui o identificador do curso, inclusive para vazio")]
    public void Atualizar_SubstituiOIdentificador()
    {
        OfertaCurso oferta = Criar(d => d with { IdentificadorDoCursoNoSistemaAcademico = "2876500" }).Value!;

        oferta.Atualizar(new Unifesspa.UniPlus.Configuracao.Domain.ValueObjects.DeclaracaoDaOfertaDeCurso(
            "ENF_BACHARELADO_MARABA", "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"])).IsSuccess.Should().BeTrue();

        oferta.IdentificadorDoCursoNoSistemaAcademico.Should().BeNull();
    }
}
