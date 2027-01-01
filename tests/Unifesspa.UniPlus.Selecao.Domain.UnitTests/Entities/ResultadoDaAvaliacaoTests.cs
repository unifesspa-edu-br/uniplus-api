namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ResultadoDaAvaliacaoTests
{
    private static readonly Guid Ato = Guid.CreateVersion7();
    private static readonly Guid Avaliacao = Guid.CreateVersion7();
    private static readonly Guid Parecer = Guid.CreateVersion7();
    private static readonly Guid Presenca = Guid.CreateVersion7();
    private static readonly ConvocacaoDaChamada Convocacao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC");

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

    [Fact]
    public void DaFaltaVigente_ComReferencias_GuardaAFalta()
    {
        ResultadoDaAvaliacao resultado = ResultadoDaAvaliacao.DaFaltaVigente(Ato, Avaliacao, Presenca);

        (resultado.AtoId, resultado.AvaliacaoId, resultado.PresencaId, resultado.Origem).Should()
            .Be((Ato, Avaliacao, Presenca, OrigemDoResultadoDaAvaliacao.Falta));
        resultado.ParecerId.Should().BeNull();
    }

    [Theory]
    [InlineData("atoId")]
    [InlineData("avaliacaoId")]
    [InlineData("presencaId")]
    public void DaFaltaVigente_SemUmaDasReferencias_Lanca(string ausente) =>
        FluentActions.Invoking(() => ResultadoDaAvaliacao.DaFaltaVigente(
                ausente == "atoId" ? Guid.Empty : Ato,
                ausente == "avaliacaoId" ? Guid.Empty : Avaliacao,
                ausente == "presencaId" ? Guid.Empty : Presenca))
            .Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be(ausente);

    [Fact]
    public void DeQuemNaoEnviou_GuardaAConvocacaoEAInscricaoSemAvaliacao()
    {
        ResultadoDaAvaliacao resultado = ResultadoDaAvaliacao.DeQuemNaoEnviou(Ato, Convocacao);

        (resultado.AtoId, resultado.Origem).Should().Be((Ato, OrigemDoResultadoDaAvaliacao.SemEnvio));
        (resultado.ConvocacaoId, resultado.InscricaoId).Should().Be((Convocacao.Id, Convocacao.InscricaoId));
        (resultado.AvaliacaoId, resultado.ParecerId).Should().Be((null, null));
    }

    public static TheoryData<Guid, ConvocacaoDaChamada> SemUmIdentificador() => new()
    {
        { Guid.Empty, Convocacao },
        { Ato, Convocacao with { Id = Guid.Empty } },
        { Ato, Convocacao with { InscricaoId = Guid.Empty } },
    };

    [Theory]
    [MemberData(nameof(SemUmIdentificador))]
    public void DeQuemNaoEnviou_SemUmIdentificador_Lanca(Guid ato, ConvocacaoDaChamada convocacao) =>
        FluentActions.Invoking(() => ResultadoDaAvaliacao.DeQuemNaoEnviou(ato, convocacao))
            .Should().Throw<ArgumentException>();
}
