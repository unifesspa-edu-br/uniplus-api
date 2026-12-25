namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDoParecerDaClassificacaoTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory(DisplayName = "Cada recusa do parecer sobre a classificação tem o status e o título do contrato")]
    [InlineData(ParecerDaClassificacaoErrorCodes.CalculoInformadoInvalido, 422, "Cálculo informado inválido")]
    [InlineData(ParecerDaClassificacaoErrorCodes.CalculoSubstituido, 409, "Cálculo substituído")]
    [InlineData(PublicacaoDoResultadoErrorCodes.CalculoNaoChegouAoFim, 422, "O cálculo da classificação não chegou ao fim")]
    [InlineData(ParecerDaClassificacaoErrorCodes.CausasDiferentes, 422, "Causas de eliminação diferentes")]
    public void Resolver_CodigoConhecido_DevolveContrato(string codigo, int status, string titulo)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);

        (resultado.Status, resultado.Title, resultado.Code).Should().Be((status, titulo, codigo));
        resultado.Type.Should().Be(MapperDoModuloDeTeste.BaseUriDeErros + codigo);
        resultado.RetryableConflict.Should().BeFalse();
    }

    [Theory(DisplayName = "As recusas dos itens do edital que valem para qualquer parecer têm o mesmo código público")]
    [InlineData(ParecerDaBancaErrorCodes.ItemDoEditalRepetido, "uniplus.selecao.parecer_da_banca.item_do_edital_repetido")]
    [InlineData(ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos, "uniplus.selecao.parecer_da_banca.itens_do_edital_nao_admitidos")]
    public void Resolver_RecusaDosItensDoEdital_DevolveContrato(string codigo, string codigoPublico)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);

        (resultado.Status, resultado.Code).Should().Be((422, codigoPublico));
    }
}
