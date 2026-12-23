namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>O que se espera da conferência das mudanças que cada assinatura faz.</summary>
internal static class ConferenciaDasMudancas
{
    public static void DeveAceitar(this DocumentoAssinadoBuilder documento, int quantidade)
    {
        MudancasDaAssinatura mudancas = documento.Conferir();

        (mudancas.Recusa, mudancas.PosicaoDaRecusada, mudancas.TipoDaExcecao).Should().Be((null, null, null));
        mudancas.Assinaturas.Should().HaveCount(quantidade);
    }

    public static void DeveRecusarPelaForma(
        this DocumentoAssinadoBuilder documento, int posicao, string tipoDaExcecao = nameof(FormatException)) =>
        documento.Conferir().DeveRecusar(RecusaDaRevisao.FormatoNaoReconhecido, posicao, tipoDaExcecao);

    public static void DeveRecusarPelaAlteracao(this DocumentoAssinadoBuilder documento, int posicao) =>
        documento.Conferir().DeveRecusar(RecusaDaRevisao.AlteracaoAlemDaAssinatura, posicao, tipoDaExcecao: null);

    public static void DeveRecusar(this MudancasDaAssinatura mudancas, RecusaDaRevisao recusa, int posicao, string? tipoDaExcecao)
    {
        (mudancas.Recusa, mudancas.PosicaoDaRecusada, mudancas.TipoDaExcecao).Should().Be((recusa, posicao, tipoDaExcecao));
        mudancas.Assinaturas.Should().HaveCount(posicao - 1);
    }
}
