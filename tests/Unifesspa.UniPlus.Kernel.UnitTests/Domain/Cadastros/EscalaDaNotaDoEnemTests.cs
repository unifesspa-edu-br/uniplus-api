namespace Unifesspa.UniPlus.Kernel.UnitTests.Domain.Cadastros;

using System.Globalization;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;

public sealed class EscalaDaNotaDoEnemTests
{
    [Fact]
    public void Maxima_E1000() => EscalaDaNotaDoEnem.Maxima.Should().Be(1000m);

    [Fact]
    public void CorteMaximo_VemDaEscalaDoEnem() =>
        TamanhosMaximosDoPesoPorAreaDoEnem.CorteMaximo.Should().Be(EscalaDaNotaDoEnem.Maxima);

    [Fact]
    public void Maxima_EmTextoInvariant_E1000() =>
        EscalaDaNotaDoEnem.Maxima.ToString(CultureInfo.InvariantCulture).Should().Be("1000");
}
