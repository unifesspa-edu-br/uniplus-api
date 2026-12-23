namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

public sealed class ErrosDaAvaliacaoDaConvocacaoTests
{
    private static readonly IDomainErrorMapper Mapper = MapperDoModuloDeTeste.Criar();

    [Theory]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.NaoEncontrada, 404, "uniplus.selecao.avaliacao.nao_encontrada", "Cadastro não encontrado")]
    [InlineData(BancaErrorCodes.NaoPermiteAssumir, 422, "uniplus.selecao.banca.nao_permite_assumir", "A banca não permite assumir cadastros")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.JaAtribuida, 409, "uniplus.selecao.avaliacao.ja_atribuida", "Cadastro já atribuído")]
    [InlineData(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, 422, "uniplus.selecao.avaliacao.limite_atingido", "Limite de cadastros atingido")]
    public void Resolver_RecusaDeQuemAssume_DevolveOContrato(string codigo, int status, string codigoPublico, string titulo)
    {
        (int Status, string Type, string Title, string Code, bool RetryableConflict) resultado =
            DomainErrorProblemDetailsFactory.Resolve(new DomainError(codigo, "detalhe"), Mapper);

        resultado.Status.Should().Be(status);
        resultado.Code.Should().Be(codigoPublico);
        resultado.Type.Should().Be(MapperDoModuloDeTeste.BaseUriDeErros + codigoPublico);
        resultado.Title.Should().Be(titulo);
        resultado.RetryableConflict.Should().BeFalse();
    }
}
