namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class SituacaoPedidaNoCursoTests
{
    [Theory(DisplayName = "Cada código publicado diz a sua situação, e sem código a consulta traz todas")]
    [InlineData("ELIMINADA", SituacaoNoCurso.Eliminada)]
    [InlineData("CLASSIFICADA_EM_OUTRO_CURSO", SituacaoNoCurso.ClassificadaEmOutroCurso)]
    [InlineData("RESULTADO_NAO_DEFINIDO", SituacaoNoCurso.ResultadoNaoDefinido)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void Ler_CodigoPublicadoOuAusente(string? codigo, SituacaoNoCurso? esperada)
    {
        Result<SituacaoNoCurso?> lida = SituacaoPedidaNoCurso.Ler(codigo);

        lida.IsSuccess.Should().BeTrue();
        lida.Value.Should().Be(esperada);
    }

    [Theory(DisplayName = "A situação que não existe é recusada no parâmetro")]
    [InlineData("OUTRA")]
    [InlineData("eliminada")]
    [InlineData(" ")]
    public void Ler_Desconhecida_Recusa(string codigo)
    {
        FieldError recusa = SituacaoPedidaNoCurso.Ler(codigo).Errors.Should().ContainSingle().Which;

        (recusa.Field, recusa.Error.Code).Should().Be(("situacao", CalculoDaClassificacaoErrorCodes.SituacaoNoCursoInvalida));
    }
}
