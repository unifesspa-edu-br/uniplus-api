namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConteudoCifradoDoParecerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(ConteudoCifradoDoParecer.TamanhoMaximoEmBytes)]
    public void Reidratar_TamanhoAceito_DevolveOsMesmosBytes(int tamanho)
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)7, tamanho)];

        ConteudoCifradoDoParecer.Reidratar(bytes).ParaBytes().Should().Equal(bytes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ConteudoCifradoDoParecer.TamanhoMaximoEmBytes + 1)]
    public void Reidratar_TamanhoForaDoLimite_Falha(int tamanho) =>
        FluentActions.Invoking(() => ConteudoCifradoDoParecer.Reidratar(new byte[tamanho]))
            .Should().Throw<ArgumentException>().WithParameterName("conteudo");

    [Fact]
    public void ParaBytes_AlterarOQueFoiDevolvido_NaoAlteraOConteudo()
    {
        ConteudoCifradoDoParecer conteudo = ConteudoCifradoDoParecer.Reidratar([1, 2]);

        conteudo.ParaBytes()[0] = 9;

        conteudo.ParaBytes().Should().Equal(1, 2);
    }
}
