namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConteudoCifradoDoParecerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(1_048_576)]
    public void Reidratar_QualquerTamanhoNaoVazio_DevolveOsMesmosBytes(int tamanho)
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)7, tamanho)];

        ConteudoCifradoDoParecer.Reidratar(bytes).ParaBytes().Should().Equal(bytes);
    }

    [Fact]
    public void Reidratar_Vazio_Falha() =>
        FluentActions.Invoking(() => ConteudoCifradoDoParecer.Reidratar([]))
            .Should().Throw<ArgumentException>().WithParameterName("conteudo");

    [Fact]
    public void ParaBytes_AlterarOQueFoiDevolvido_NaoAlteraOConteudo()
    {
        ConteudoCifradoDoParecer conteudo = ConteudoCifradoDoParecer.Reidratar([1, 2]);

        conteudo.ParaBytes()[0] = 9;

        conteudo.ParaBytes().Should().Equal(1, 2);
    }
}
