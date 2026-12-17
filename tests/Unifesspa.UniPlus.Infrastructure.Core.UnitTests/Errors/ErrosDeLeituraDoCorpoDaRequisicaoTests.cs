namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Errors;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ErrosDeLeituraDoCorpoDaRequisicaoTests
{
    [Theory]
    [InlineData(InvalidRequestErrorCodes.MissingBody, "uniplus.requisicao.corpo_ausente")]
    [InlineData(InvalidRequestErrorCodes.Malformed, "uniplus.requisicao.malformada")]
    [InlineData(InvalidRequestErrorCodes.InvalidValue, "uniplus.requisicao.valor_invalido")]
    public void GetMappings_RecusaDeLeituraDoCorpo_ResponderComRequisicaoInvalida400(string codigo, string codigoPublico)
    {
        DomainErrorMapping mapeamento = new KernelDomainErrorRegistration().GetMappings().Single(par => par.Key == codigo).Value;

        mapeamento.Status.Should().Be(400);
        mapeamento.Code.Should().Be(codigoPublico);
    }
}
