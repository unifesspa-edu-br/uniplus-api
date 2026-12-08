namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class FormatosTodasAsRecusasTests
{
    [Fact]
    public void Criar_ItensInvalidos_DevolveTodasNaOrdem()
    {
        Result<FormatosPermitidos> resultado = FormatosPermitidos.Criar(false, [("DOCX", 0), ("PDF", null), ("PDF", -1)]);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("[0]", "FormatosPermitidos.FormatoInvalido"), ("[0]", "FormatosPermitidos.TamanhoMaximoBytesMaxInvalido"),
            ("[2]", "FormatosPermitidos.FormatoDuplicado"), ("[2]", "FormatosPermitidos.TamanhoMaximoBytesMaxInvalido"));
    }

    [Fact]
    public void Criar_QualquerComListaInvalida_DevolveTodasNaOrdem()
    {
        Result<FormatosPermitidos> resultado = FormatosPermitidos.Criar(true, [("DOCX", 0)]);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            (null, "FormatosPermitidos.QualquerComFormatosEspecificos"), ("[0]", "FormatosPermitidos.FormatoInvalido"),
            ("[0]", "FormatosPermitidos.TamanhoMaximoBytesMaxInvalido"));
    }
}
