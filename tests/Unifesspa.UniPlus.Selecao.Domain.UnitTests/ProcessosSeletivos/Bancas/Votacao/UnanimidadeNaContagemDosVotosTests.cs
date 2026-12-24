namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.Votacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using static RegrasEVotosDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.Enums.SentidoDoMotivo;

/// <summary>Por unanimidade decidem os votos registrados; divididos, vale o que o edital declara (UNI-REQ-0275).</summary>
public sealed class UnanimidadeNaContagemDosVotosTests
{
    [Fact]
    public void Apurar_AbaixoDoQuorumComVotosIguais_DizQuantosFaltam() =>
        Apurar(PorUnanimidade(5, 3, ResultadoSemUnanimidade.Desfavoravel), "PF F").Should().Be(new FaltamVotos(1));

    [Theory]
    [InlineData("PF F", Favoravel)]
    [InlineData("PD D D", Desfavoravel)]
    [InlineData("F F", Favoravel)]
    public void Apurar_VotosRegistradosIguais_Decidem(string votos, SentidoDoMotivo sentido) =>
        Apurar(PorUnanimidade(5, 2, ResultadoSemUnanimidade.NovaVotacao), votos).Should().Be(new SentidoApurado(sentido));

    [Theory]
    [InlineData(ResultadoSemUnanimidade.Favoravel, "PF D D", Favoravel)]
    [InlineData(ResultadoSemUnanimidade.Favoravel, "PD F", Favoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, "PF F D", Desfavoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, "PF D", Desfavoravel)]
    [InlineData(ResultadoSemUnanimidade.Desfavoravel, "F D", Desfavoravel)]
    public void Apurar_VotosDivididos_ValeOResultadoDoEditalSemODesempateDaPresidencia(
        ResultadoSemUnanimidade declarado, string votos, SentidoDoMotivo sentido) =>
        Apurar(PorUnanimidade(3, 2, declarado), votos)
            .Should().Be(new SentidoApurado(sentido) { PelaRegraSemUnanimidade = true });

    [Theory]
    [InlineData("PF F D")]
    [InlineData("PF D")]
    [InlineData("F D")]
    public void Apurar_VotosDivididosComNovaVotacao_ExigeNovaVotacao(string votos) =>
        Apurar(PorUnanimidade(3, 2, ResultadoSemUnanimidade.NovaVotacao), votos).Should().Be(new ExigeNovaVotacao());

    [Theory]
    [InlineData("PF", Favoravel)]
    [InlineData("PD", Desfavoravel)]
    public void Apurar_BancaDeUmIntegrante_OVotoUnicoDecide(string voto, SentidoDoMotivo sentido) =>
        Apurar(PorUnanimidade(1, 1, semUnanimidade: null), voto).Should().Be(new SentidoApurado(sentido));
}
