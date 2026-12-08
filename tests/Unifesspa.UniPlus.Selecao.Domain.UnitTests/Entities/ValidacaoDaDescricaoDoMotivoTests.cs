namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

public sealed class ValidacaoDaDescricaoDoMotivoTests
{
    [Fact]
    public void ValidarDescricao_NuloETamanhoExcedido_AcumulaRecusas()
    {
        Result<string> resultado = ValidacaoDoMotivo.ValidarDescricao(new string('a', 501) + '\0');

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("descricao", MotivoDeDecisaoErrorCodes.DescricaoCaractereInvalido),
            ("descricao", MotivoDeDecisaoErrorCodes.DescricaoTamanho));
    }
}
