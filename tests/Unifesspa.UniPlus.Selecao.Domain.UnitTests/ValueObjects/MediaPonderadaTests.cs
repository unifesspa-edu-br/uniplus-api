namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class MediaPonderadaTests
{
    [Fact]
    public void Criar_SomaNegativa_Recusa()
    {
        Func<MediaPonderada> criar = () => new MediaPonderada(-1m, 1m);
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Criar_PesosNaoPositivos_Recusa(int pesos)
    {
        Func<MediaPonderada> criar = () => new MediaPonderada(1m, pesos);
        criar.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Valor_OrdemDasOperacoes_PreservaPrecisaoDecimal()
    {
        MediaPonderada media = new(13807m, 23m);
        (1.15m * media.SomaPonderada / media.SomaDosPesos).Should().Be(690.35m);
        (media.Valor * 1.15m).Should().Be(690.34999999999999999999999999m);
    }
}
