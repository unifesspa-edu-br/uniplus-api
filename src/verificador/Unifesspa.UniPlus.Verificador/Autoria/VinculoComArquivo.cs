namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Text.RegularExpressions;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>Reconhece o destino que é um arquivo de outra pasta ou máquina, e não um endereço da internet.</summary>
internal static partial class VinculoComArquivo
{
    /// <summary>
    /// Confere um destino que nunca é uma parte do próprio documento, como a relação externa do Office: o que começa com
    /// barra ou com "./" também é caminho de arquivo.
    /// </summary>
    /// <exception cref="AutoriaNaoRetiradaException">Quando o destino é outro arquivo.</exception>
    public static void Recusar(string? destino) => Exigir(!CaminhoDeArquivo().IsMatch(destino ?? string.Empty), VinculoComOutroArquivo);

    /// <summary>Confere uma ligação do ODF, em que "./" aponta uma parte do próprio pacote, e a barra no começo, fora dele.</summary>
    /// <exception cref="AutoriaNaoRetiradaException">Quando a ligação aponta para um arquivo de fora do pacote.</exception>
    public static void RecusarForaDoPacoteOdf(string destino) =>
        Exigir(!CaminhoForaDoPacoteOdf().IsMatch(destino), VinculoComOutroArquivo);

    /// <summary>Confere a instrução de um campo do Word, em que o caminho vem entre aspas ou depois de um espaço.</summary>
    /// <exception cref="AutoriaNaoRetiradaException">Quando a instrução aponta para outro arquivo.</exception>
    public static void RecusarNaInstrucao(string instrucao) =>
        Exigir(
            !CaminhoNaInstrucao().IsMatch(instrucao) && !CaminhoComBarraNaInstrucao().IsMatch(TextoDeFormatacao().Replace(instrucao, " ")),
            VinculoComOutroArquivo);

    /// <summary>Confere uma fórmula do ODF, em que o outro arquivo vem entre aspas simples.</summary>
    /// <exception cref="AutoriaNaoRetiradaException">Quando a fórmula lê outro arquivo.</exception>
    public static void RecusarNaFormula(string formula) =>
        Exigir(!formula.Contains("'file:", StringComparison.OrdinalIgnoreCase), VinculoComOutroArquivo);

    [GeneratedRegex(@"^\s*(file:|[a-z]:[\\/]|[\\/]|\.\.?[\\/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CaminhoDeArquivo();

    [GeneratedRegex(@"^\s*(file:|[a-z]:[\\/]|[\\/]|\.\.[\\/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CaminhoForaDoPacoteOdf();

    [GeneratedRegex(@"[\s""](file:|[a-z]:[\\/]|\\\\|\.\.[\\/])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CaminhoNaInstrucao();

    // Entre aspas, a barra no começo basta; solta, exige uma pasta depois dela, para não confundir com a divisão de uma conta.
    [GeneratedRegex(@"""\.?//?[^\s""/\\]|\s\.?//?[^\s""/\\]+/", RegexOptions.CultureInvariant)]
    private static partial Regex CaminhoComBarraNaInstrucao();

    // O formato de data ou número e o texto posto antes ou depois do valor podem ter barra e não são caminho.
    [GeneratedRegex(@"\\[@#*bf]\s*""[^""]*""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TextoDeFormatacao();
}
