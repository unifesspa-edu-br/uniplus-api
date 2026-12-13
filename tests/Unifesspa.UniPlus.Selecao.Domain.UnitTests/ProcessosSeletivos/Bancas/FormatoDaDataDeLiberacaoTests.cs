namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using Xunit;

public sealed class FormatoDaDataDeLiberacaoTests
{
    [Theory]
    [InlineData("2026-12-12Z", false)]
    [InlineData("12/12/2026 12:00:00Z", false)]
    [InlineData("2026-12-12T12:00:00.1234567Z", true)]
    [InlineData("2026-12-12T12:00:00+00:00", true)]
    [InlineData("2026-12-12T12:00:00-03:00", true)]
    [InlineData("2026-12-12T12:00:00", false)]
    [InlineData("amanhã", false)]
    public void TentarLerData_FormatoDoInstante_Confere(string texto, bool valido)
    {
        LeituraDaDataDeLiberacao.Ler(texto).HasValue.Should().Be(valido);
    }
}
