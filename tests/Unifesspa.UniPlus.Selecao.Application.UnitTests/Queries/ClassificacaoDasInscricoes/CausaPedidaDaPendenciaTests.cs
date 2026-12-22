namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ClassificacaoDasInscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class CausaPedidaDaPendenciaTests
{
    [Theory(DisplayName = "Cada código publicado diz a sua causa")]
    [InlineData("CONFLITO_DO_INEP", CausaDaPendenciaDoCalculo.ConflitoDoInep)]
    [InlineData("CONSULTA_AO_INEP_INCOMPLETA", CausaDaPendenciaDoCalculo.ConsultaAoInepIncompleta)]
    [InlineData("SEM_MODALIDADE", CausaDaPendenciaDoCalculo.SemModalidade)]
    [InlineData("NOTA_AUSENTE", CausaDaPendenciaDoCalculo.NotaAusente)]
    [InlineData("NOTA_DIVERGENTE", CausaDaPendenciaDoCalculo.NotaDivergente)]
    [InlineData("DADO_DE_DESEMPATE_AUSENTE", CausaDaPendenciaDoCalculo.DadoDeDesempateAusente)]
    [InlineData("LINHAS_DO_INEP_ELIMINADAS", CausaDaPendenciaDoCalculo.LinhasDoInepEliminadas)]
    public void Ler_CodigoPublicado(string codigo, CausaDaPendenciaDoCalculo esperada) =>
        CausaPedidaDaPendencia.Ler(codigo).Value.Should().Be(esperada);

    [Theory(DisplayName = "Sem causa, ou com causa que não existe, a consulta é recusada no parâmetro")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("OUTRA")]
    public void Ler_AusenteOuDesconhecida_Recusa(string? codigo)
    {
        Result<CausaDaPendenciaDoCalculo> lida = CausaPedidaDaPendencia.Ler(codigo);

        lida.IsFailure.Should().BeTrue();
        FieldError recusa = lida.Errors.Should().ContainSingle().Which;
        recusa.Field.Should().Be("causa");
        recusa.Error.Code.Should().Be(CalculoDaClassificacaoErrorCodes.CausaDaPendenciaInvalida);
    }
}
