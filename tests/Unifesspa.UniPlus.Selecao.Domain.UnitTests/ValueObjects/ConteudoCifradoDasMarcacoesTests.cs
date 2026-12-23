namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConteudoCifradoDasMarcacoesTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes)]
    public void Reidratar_TamanhoAceito_DevolveOsMesmosBytes(int tamanho)
    {
        byte[] bytes = [.. Enumerable.Repeat((byte)7, tamanho)];

        ConteudoCifradoDasMarcacoes.Reidratar(bytes).ParaBytes().Should().Equal(bytes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes + 1)]
    public void Reidratar_TamanhoForaDoLimite_Falha(int tamanho) =>
        FluentActions.Invoking(() => ConteudoCifradoDasMarcacoes.Reidratar(new byte[tamanho]))
            .Should().Throw<ArgumentException>().WithParameterName("conteudo");

    [Fact]
    public void TamanhoMaximo_DasMarcacoes_SaoSessentaEQuatroKibibytes() =>
        ConteudoCifradoDasMarcacoes.TamanhoMaximoEmBytes.Should().Be(65_536);

    [Fact]
    public void ParaBytes_AlterarOQueFoiDevolvido_NaoAlteraOConteudo()
    {
        ConteudoCifradoDasMarcacoes conteudo = ConteudoCifradoDasMarcacoes.Reidratar([1, 2]);

        conteudo.ParaBytes()[0] = 9;

        conteudo.ParaBytes().Should().Equal(1, 2);
    }
}
