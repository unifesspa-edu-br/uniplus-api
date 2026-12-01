namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class InicioDaInscricaoTests
{
    [Fact]
    public void Iniciar_ComFormularioDoCpf_CriaInscricaoComProdutor()
    {
        Result<Inscricao> resultado = Iniciar("conta", RespostasAdmitidasDeTeste.ComFormularioDoCpf());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Formulario.FormulariosDasRespostas.FormularioDoDado(ConjuntoBasicoDaInscricao.Cpf).Should().Be("INSCRICAO");
    }

    [Fact]
    public void Iniciar_SemFormularioDoCpf_RecusaInscricao()
    {
        Result<Inscricao> resultado = Iniciar("conta", SemFormulario());

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico);
    }

    [Fact]
    public void Iniciar_SemContaESemFormularioDoCpf_AcumulaRecusasNaOrdem()
    {
        Result<Inscricao> resultado = Iniciar("", SemFormulario());

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            InscricaoErrorCodes.ContaIdObrigatorio, FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico);
    }

    [Fact]
    public void Iniciar_SemContaSemEmissorESemFormularioDoCpf_DevolveAsTresRecusasNaOrdem()
    {
        Result<Inscricao> resultado = Inscricao.Iniciar(Guid.NewGuid(), PersonasDeTeste.FernandaDrumond, "", "", Guid.NewGuid(), SemFormulario());

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            InscricaoErrorCodes.ContaIdObrigatorio, InscricaoErrorCodes.EmissorObrigatorio, FormularioProcessoErrorCodes.InscricaoSemConjuntoBasico);
    }

    private static RespostasAdmitidas SemFormulario() =>
        RespostasAdmitidasDeTeste.ComFormularioDoCpf() with { Formularios = FormulariosDasRespostas.Vazio };

    private static Result<Inscricao> Iniciar(string conta, RespostasAdmitidas admitidas) =>
        Inscricao.Iniciar(Guid.NewGuid(), PersonasDeTeste.FernandaDrumond, conta, "https://issuer", Guid.NewGuid(), admitidas);
}
