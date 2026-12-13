namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class DeclaracoesDaSessaoEDaLiberacaoTests
{
    [Theory]
    [InlineData("PRESENCIAL", "Sala 1", null)]
    [InlineData("VIDEOCONFERENCIA", null, "https://instituicao.example/sala")]
    public void Violacoes_SessaoCoerente_NaoRecusa(string forma, string? local, string? endereco)
    {
        DeclaracoesDaSessaoEDaLiberacao.Violacoes(new(forma, local, endereco), null, "bancas[0]").Should().BeEmpty();
    }

    [Theory]
    [InlineData("PRESENCIAL", null, null)]
    [InlineData("PRESENCIAL", "Sala 1", "https://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", null, "http://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", "Sala 1", "https://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", null, "https://usuario@instituicao.example")]
    [InlineData("OUTRA", null, null)]
    public void Violacoes_SessaoIncoerente_Recusa(string forma, string? local, string? endereco)
    {
        DeclaracoesDaSessaoEDaLiberacao.Violacoes(new(forma, local, endereco), null, "bancas[0]")
            .Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData("2026-12-12T12:00:00Z", true)]
    [InlineData("2026-12-12T12:00:00+00:00", true)]
    [InlineData("2026-12-12T12:00:00-03:00", false)]
    [InlineData("2026-12-12T12:00:00", false)]
    [InlineData("invalida", false)]
    [InlineData(null, false)]
    public void TentarLerData_ExigeInstanteUtc(string? texto, bool valido)
    {
        DeclaracoesDaSessaoEDaLiberacao.TentarLerData(texto, out _).Should().Be(valido);
    }

    [Fact]
    public void Violacoes_DeclaracoesIndependentesInvalidas_AcumulaNaOrdem()
    {
        DeclaracoesDaSessaoEDaLiberacao.Violacoes(new("PRESENCIAL", null, null), new("invalida"), "bancas[0]")
            .Select(static erro => erro.Error.Code).Should().Equal(
                BancaErrorCodes.FormaDaSessaoIncoerente, BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente);
    }

    [Fact]
    public void Violacoes_DeclaracoesAusentes_NaoRecusa()
    {
        DeclaracoesDaSessaoEDaLiberacao.Violacoes(null, null, "bancas[0]").Should().BeEmpty();
    }
}
