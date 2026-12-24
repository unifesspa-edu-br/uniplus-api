namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ErrosDoResultadoDaChamadaTests
{
    [Fact(DisplayName = "O resultado não encontrado responde 404 com o código e o título do contrato")]
    public void Resolver_NaoEncontrado_DevolveOContrato()
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(ResultadoDaChamadaErrors.NaoEncontrado(), MapperDoModuloDeTeste.Criar());

        resultado.Status.Should().Be(404);
        resultado.Code.Should().Be("uniplus.selecao.resultado_da_chamada.nao_encontrado");
        resultado.Title.Should().Be("Resultado não encontrado");
        resultado.RetryableConflict.Should().BeFalse();
    }
}
