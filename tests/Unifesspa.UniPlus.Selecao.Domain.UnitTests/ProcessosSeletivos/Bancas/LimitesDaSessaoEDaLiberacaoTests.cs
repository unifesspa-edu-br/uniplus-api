namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class LimitesDaSessaoEDaLiberacaoTests
{
    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Criar_LocalPresencialNoLimite_ConfereComprimento(int comprimento, bool aceito)
    {
        SessaoDaBanca.Criar("PRESENCIAL", new string('a', comprimento), null, "banca de teste").IsSuccess.Should().Be(aceito);
    }

    [Fact]
    public void Criar_EnderecoHttpsComCredenciais_Recusa()
    {
        SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://usuario:senha@instituicao.example/sala", "banca de teste")
            .IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Criar_EnderecoHttpsComEspacos_NormalizaAutoridade()
    {
        SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "  HTTPS://INSTITUICAO.EXAMPLE/sala  ", "banca de teste")
            .Value!.EnderecoInstitucional.Should().Be("https://instituicao.example/sala");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(60, false)]
    [InlineData(-180, false)]
    public void Criar_DataComDeslocamento_ExigeUtc(int minutos, bool aceito)
    {
        var data = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.FromMinutes(minutos));
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "banca de teste").IsSuccess.Should().Be(aceito);
    }
}
