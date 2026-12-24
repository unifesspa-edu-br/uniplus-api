namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed class ResultadoDaAvaliacaoTests
{
    private static readonly Guid Ato = Guid.CreateVersion7();
    private static readonly Guid Avaliacao = Guid.CreateVersion7();
    private static readonly Guid Parecer = Guid.CreateVersion7();

    [Fact]
    public void DoParecerVigente_GuardaOAtoAAvaliacaoEOParecer()
    {
        ResultadoDaAvaliacao resultado = ResultadoDaAvaliacao.DoParecerVigente(Ato, Avaliacao, Parecer);

        resultado.Id.Should().NotBeEmpty();
        (resultado.AtoId, resultado.AvaliacaoId, resultado.ParecerId, resultado.Origem).Should()
            .Be((Ato, Avaliacao, Parecer, OrigemDoResultadoDaAvaliacao.Parecer));
    }

    [Theory]
    [InlineData("atoId")]
    [InlineData("avaliacaoId")]
    [InlineData("parecerId")]
    public void DoParecerVigente_SemUmaDasReferencias_Lanca(string ausente) =>
        FluentActions.Invoking(() => ResultadoDaAvaliacao.DoParecerVigente(
                ausente == "atoId" ? Guid.Empty : Ato,
                ausente == "avaliacaoId" ? Guid.Empty : Avaliacao,
                ausente == "parecerId" ? Guid.Empty : Parecer))
            .Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be(ausente);
}
