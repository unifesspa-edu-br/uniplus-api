namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed class ApuracaoDaCondicaoDoInepTests
{
    public static TheoryData<EvidenciaDoRetornoDoInep, SituacaoDaCondicao> Evidencias => new()
    {
        { EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2024), SituacaoDaCondicao.NaoCumprida },
        { EvidenciaDoRetornoDoInep.InscricoesAindaAbertas(2024), SituacaoDaCondicao.EmApuracao },
        { EvidenciaDoRetornoDoInep.InscricaoForaDoUltimoEnvio(2024), SituacaoDaCondicao.EmApuracao },
        { EvidenciaDoRetornoDoInep.ConsultaIncompleta(2024, 1, 2), SituacaoDaCondicao.EmApuracao },
        { EvidenciaDoRetornoDoInep.ConsultaAindaNaoGerada(2024), SituacaoDaCondicao.EmApuracao },
        { EvidenciaDoRetornoDoInep.ConflitoPendente(2024), SituacaoDaCondicao.EmApuracao },
        { EvidenciaDoRetornoDoInep.ComResultado(2024), SituacaoDaCondicao.Cumprida },
        { EvidenciaDoRetornoDoInep.SemResultado(2024), SituacaoDaCondicao.NaoCumprida },
    };

    [Theory]
    [MemberData(nameof(Evidencias))]
    public void Avaliar_CadaFormaDaEvidencia_DevolveSituacao(EvidenciaDoRetornoDoInep evidencia, SituacaoDaCondicao esperada)
    {
        CondicaoDeHomologacao condicao = CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2024, "MOTIVO");
        AvaliacaoDaCondicao avaliacao = ApuracaoDaCondicaoDoInep.Avaliar(condicao, Ternario.Verdadeiro, evidencia);
        avaliacao.Situacao.Should().Be(esperada);
        avaliacao.Evidencia.Should().Be(evidencia);
        avaliacao.Condicao.Should().Be(condicao);
    }

    [Theory]
    [InlineData(Ternario.Falso, SituacaoDaCondicao.Cumprida)]
    [InlineData(Ternario.Indeterminado, SituacaoDaCondicao.EmApuracao)]
    public void Avaliar_EnquadramentoSemConfirmacao_TemPrecedencia(Ternario enquadramento, SituacaoDaCondicao esperada)
    {
        CondicaoDeHomologacao condicao = CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2024, "MOTIVO");
        ApuracaoDaCondicaoDoInep.Avaliar(condicao, enquadramento, EvidenciaDoRetornoDoInep.SemResultado(2024)).Situacao.Should().Be(esperada);
    }
    [Fact]
    public void Avaliar_EvidenciaDeOutraEdicao_Recusa()
    {
        CondicaoDeHomologacao condicao = CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2024, "MOTIVO");
        Action avaliar = () => ApuracaoDaCondicaoDoInep.Avaliar(condicao, Ternario.Verdadeiro, EvidenciaDoRetornoDoInep.ComResultado(2025));
        avaliar.Should().Throw<ArgumentException>().WithParameterName("evidencia");
    }
}
