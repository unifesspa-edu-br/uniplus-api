namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class DimensaoConformidadeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("/blocoDesconhecido/campo")]
    public void DoBlocoDoDocumento_PonteiroInvalido_LancaArgumentOutOfRangeException(string? ponteiro)
    {
        Action act = () => DimensaoConformidade.DoBlocoDoDocumento(ponteiro);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
