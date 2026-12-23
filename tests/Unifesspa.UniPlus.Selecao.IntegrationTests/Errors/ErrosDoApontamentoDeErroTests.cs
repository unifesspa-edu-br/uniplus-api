namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDoApontamentoDeErroTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory(DisplayName = "Cada recusa do apontamento de erro tem o status e o título do contrato")]
    [InlineData(ApontamentoDaClassificacaoErrorCodes.TextoInvalido, 422, "Texto do erro inválido")]
    [InlineData(ApontamentoDaClassificacaoErrorCodes.AlvoIncompleto, 422, "Inscrição e curso incompletos")]
    [InlineData(ApontamentoDaClassificacaoErrorCodes.Repetido, 409, "Erro já apontado")]
    [InlineData(ApontamentoDaClassificacaoErrorCodes.ResultadoJaPublicado, 409, "Resultado já publicado")]
    public void Resolver_CodigoConhecido_DevolveContrato(string codigo, int status, string titulo)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);

        (resultado.Status, resultado.Title, resultado.Code).Should().Be((status, titulo, codigo));
        resultado.Type.Should().Be(MapperDoModuloDeTeste.BaseUriDeErros + codigo);
    }
}
