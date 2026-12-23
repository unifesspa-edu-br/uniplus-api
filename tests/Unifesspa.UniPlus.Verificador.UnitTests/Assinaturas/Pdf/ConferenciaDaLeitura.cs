namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>O que se espera da leitura de uma revisão só, montada com a diferença que o teste indica.</summary>
internal static class ConferenciaDaLeitura
{
    public static void DeveSerLida(Action<RevisaoEscritaBuilder> diferencas) =>
        new PdfAssinadoBuilder().ComRevisao(diferencas).Ler().DeveTerLido(1);

    public static void DeveSerRecusadaPelaForma(Action<RevisaoEscritaBuilder> diferencas) =>
        new PdfAssinadoBuilder().ComRevisao(diferencas).Ler().DeveRecusarPelaForma(1);

    public static void DeveSerRecusadaPelaAlteracao(Action<RevisaoEscritaBuilder> diferencas) =>
        new PdfAssinadoBuilder().ComRevisao(diferencas).Ler().DeveRecusarPelaAlteracao(1);

    public static void DeveTerLido(this ResultadoDaLeituraDasRevisoes resultado, int quantidade)
    {
        resultado.Recusa.Should().BeNull();
        resultado.ForamLidas.Should().BeTrue();
        resultado.Revisoes.Should().HaveCount(quantidade);
    }

    public static void DeveRecusarPelaForma(
        this ResultadoDaLeituraDasRevisoes resultado, int posicao, string tipoDaExcecao = nameof(FormatException)) =>
        DeveRecusar(resultado, RecusaDaRevisao.FormatoNaoReconhecido, posicao, tipoDaExcecao);

    public static void DeveRecusarPelaAlteracao(this ResultadoDaLeituraDasRevisoes resultado, int posicao) =>
        DeveRecusar(resultado, RecusaDaRevisao.AlteracaoAlemDaAssinatura, posicao, tipoDaExcecao: null);

    private static void DeveRecusar(
        ResultadoDaLeituraDasRevisoes resultado, RecusaDaRevisao recusa, int posicao, string? tipoDaExcecao)
    {
        (resultado.Recusa, resultado.PosicaoDaRecusada, resultado.TipoDaExcecao).Should().Be((recusa, posicao, tipoDaExcecao));
        resultado.ForamLidas.Should().BeFalse();
        resultado.Revisoes.Should().HaveCount(posicao - 1);
    }
}
