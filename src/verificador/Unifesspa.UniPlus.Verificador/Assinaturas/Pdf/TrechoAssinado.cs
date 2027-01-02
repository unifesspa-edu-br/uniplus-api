namespace Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;

using Unifesspa.UniPlus.Verificador.Pdf;

/// <summary>O que uma assinatura cobre: o arquivo do começo até o bloco dela e, depois dele, até o fim.</summary>
/// <param name="Comeco">Onde começa a primeira parte; o único valor permitido é zero.</param>
/// <param name="FimDaPrimeiraParte">A posição seguinte ao último byte da primeira parte.</param>
/// <param name="ComecoDaSegundaParte">A posição do primeiro byte depois do bloco da assinatura.</param>
/// <param name="Fim">A posição seguinte ao último byte coberto.</param>
public sealed record TrechoAssinado(int Comeco, int FimDaPrimeiraParte, int ComecoDaSegundaParte, long Fim)
{
    /// <exception cref="FormatException">Quando a assinatura não declara o trecho com quatro inteiros.</exception>
    internal static TrechoAssinado De(ValorDoPdf.Dicionario assinatura) =>
        assinatura.InteirosObrigatorios("ByteRange") is [int comeco, int tamanho, int comecoDaSegunda, int tamanhoDaSegunda]
            ? new TrechoAssinado(comeco, comeco + tamanho, comecoDaSegunda, (long)comecoDaSegunda + tamanhoDaSegunda)
            : throw new FormatException("O trecho assinado não tem quatro números.");

    /// <summary>
    /// Diz se só o bloco da própria assinatura fica de fora. A última revisão do arquivo precisa ser coberta até o último byte;
    /// nas anteriores, a quebra de linha depois de <c>%%EOF</c> pode ficar de fora.
    /// </summary>
    internal bool CobreTudoMenos(ValorDoPdf.Texto bloco, RevisaoDoPdf revisao, int tamanhoDoArquivo) =>
        Comeco == 0
        && (FimDaPrimeiraParte, ComecoDaSegundaParte) == bloco.PosicaoEmHexadecimal
        && (Fim == revisao.Fim || (Fim == revisao.DepoisDoEof && revisao.Fim < tamanhoDoArquivo));
}
