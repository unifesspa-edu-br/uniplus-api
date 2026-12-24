namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RevisaoDoRegistroTests
{
    [Fact(DisplayName = "Sem registro, a revisão é zero, e é ela que a primeira mudança informa")]
    public void SemRegistro_EhZero()
    {
        RevisaoDoRegistro.SemRegistro.ETag.Should().Be("\"0\"");
        RevisaoDoRegistro.SemRegistro.Conferir(PrecondicaoIfMatch.DeTags(["\"0\""])).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Só a revisão em vigor permite mudar: a ausente, a que aceita qualquer uma e a antiga são recusadas")]
    public void Conferir_SoAEmVigor()
    {
        RevisaoDoRegistro emVigor = new(7);
        PrecondicaoIfMatch[] lidas = [PrecondicaoIfMatch.Ausente, PrecondicaoIfMatch.Curinga, PrecondicaoIfMatch.DeTags(["\"6\""]), PrecondicaoIfMatch.DeTags(["\"7\""])];

        lidas.Select(lida => emVigor.Conferir(lida).Error?.Code).Should().Equal(
            CadastroDaBancaErrorCodes.RevisaoNaoInformada, CadastroDaBancaErrorCodes.RevisaoNaoInformada, CadastroDaBancaErrorCodes.Desatualizado, null);
    }
}
