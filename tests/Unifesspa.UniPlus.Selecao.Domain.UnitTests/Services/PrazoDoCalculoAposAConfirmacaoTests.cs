namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class PrazoDoCalculoAposAConfirmacaoTests
{
    private static readonly DateTimeOffset ConfirmadaEm = new(2027, 1, 21, 18, 0, 0, TimeSpan.Zero);

    [Theory(DisplayName = "O prazo corre até um instante antes dos cinco minutos e acaba no quinto minuto exato")]
    [InlineData(0, true)]
    [InlineData(2_999_999_999, true)]
    [InlineData(3_000_000_000, false)]
    [InlineData(3_000_000_001, false)]
    public void AindaCorre(long ticksDepois, bool esperado) =>
        PrazoDoCalculoAposAConfirmacao.AindaCorre(ConfirmadaEm, ConfirmadaEm.AddTicks(ticksDepois)).Should().Be(esperado);

    [Fact(DisplayName = "O prazo é de cinco minutos")]
    public void Duracao() => PrazoDoCalculoAposAConfirmacao.Duracao.Should().Be(TimeSpan.FromMinutes(5));
}
