namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>
/// Junta a instrução dos campos do Word, que pode vir repartida em vários trechos e ter outro campo dentro, e recusa o campo
/// que mostra um dado retirado ou lê outro arquivo.
/// </summary>
internal sealed partial class CamposDoWord
{
    private static readonly FrozenSet<string> QueMostramAutoria = FrozenSet.ToFrozenSet(
        ["AUTHOR", "LASTSAVEDBY", "USERNAME", "USERINITIALS", "USERADDRESS", "KEYWORDS", "COMMENTS", "TEMPLATE"],
        StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> QueMostramPropriedade =
        FrozenSet.ToFrozenSet(["DOCPROPERTY", "INFO"], StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> PropriedadesQueFicam = FrozenSet.ToFrozenSet(
        [
            "Title", "Subject", "Language", "Pages", "Words", "Characters", "CharactersWithSpaces", "Lines", "Paragraphs", "Bytes",
            "CreateTime", "LastSavedTime", "LastPrinted", "RevisionNumber", "TotalEditingTime", "NameOfApplication", "Security",
            "CreateDate", "SaveDate", "PrintDate", "EditTime", "RevNum", "NumPages", "NumWords", "NumChars", "FileName", "FileSize",
        ],
        StringComparer.OrdinalIgnoreCase);

    private const string NomeDoArquivo = "FileName";

    private readonly Stack<StringBuilder> _instrucoesAbertas = [];

    /// <exception cref="AutoriaNaoRetiradaException">Quando a instrução completa não é aceita.</exception>
    public static void Conferir(string instrucao)
    {
        Match campo = NomeEArgumento().Match(instrucao);
        string nome = campo.Groups["nome"].Value;
        string? propriedade = QueMostramPropriedade.Contains(nome) ? campo.Groups["argumento"].Value : null;
        bool mostraRetirado = QueMostramAutoria.Contains(nome)
            || (propriedade is not null && !PropriedadesQueFicam.Contains(propriedade));
        bool mostraAPasta = NomeDoArquivo.Equals(propriedade ?? nome, StringComparison.OrdinalIgnoreCase) && ComAPasta().IsMatch(instrucao);

        Exigir(!mostraRetirado && !mostraAPasta, CampoQueMostraAutoria);
        VinculoComArquivo.RecusarNaInstrucao(instrucao);
    }

    /// <param name="marca">O <c>fldCharType</c>: começo do campo, fim da instrução ou fim do campo.</param>
    public void Marcar(string? marca)
    {
        if (marca == "begin")
        {
            _instrucoesAbertas.Push(new StringBuilder());
        }
        else if (_instrucoesAbertas.TryPeek(out StringBuilder? instrucao))
        {
            Conferir(instrucao.ToString());
            instrucao.Clear();
            Fechar(marca);
        }
    }

    public void Acrescentar(string trecho)
    {
        if (_instrucoesAbertas.TryPeek(out StringBuilder? instrucao))
        {
            instrucao.Append(trecho);
        }
    }

    private void Fechar(string? marca)
    {
        if (marca == "end")
        {
            _instrucoesAbertas.Pop();
        }
    }

    [GeneratedRegex(@"^\s*(?<nome>\w+)\s*(""(?<argumento>[^""]*)""|(?<argumento>\S*))", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex NomeEArgumento();

    // A opção \p acrescenta ao nome do arquivo a pasta em que ele estava.
    [GeneratedRegex(@"\\p(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ComAPasta();
}
