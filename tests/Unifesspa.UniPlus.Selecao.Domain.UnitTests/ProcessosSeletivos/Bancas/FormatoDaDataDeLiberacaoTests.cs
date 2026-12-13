namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class FormatoDaDataDeLiberacaoTests
{
    [Theory]
    [InlineData("2026-12-12Z", false)]
    [InlineData("12/12/2026 12:00:00Z", false)]
    [InlineData("2026-12-12T12:00:00.1234567Z", true)]
    [InlineData("2026-12-12T12:00:00+00:00", true)]
    public void TentarLerData_FormatoDoInstante_Confere(string texto, bool valido)
    {
        DeclaracoesDaSessaoEDaLiberacao.TentarLerData(texto, out _).Should().Be(valido);
    }
}
