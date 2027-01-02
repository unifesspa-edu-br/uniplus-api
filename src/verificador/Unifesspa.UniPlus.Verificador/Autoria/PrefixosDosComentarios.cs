namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

/// <summary>
/// O "Nome:" que o Excel escreve no começo do texto de cada comentário. É lido antes da cópia porque pode estar repartido
/// entre trechos com formatação diferente, e só sai quando é o nome de um autor registrado na parte.
/// </summary>
internal sealed partial class PrefixosDosComentarios
{
    public const string Autor = "author";
    public const string Comentario = "comment";
    public const string Trecho = "t";

    private readonly List<string> _autores = [];
    private readonly List<StringBuilder> _comecos = [];
    private int _comentario = -1;
    private int _aRetirar;
    private bool _trocado;

    private PrefixosDosComentarios()
    {
    }

    private int MaiorPrefixo => _autores.Select(static autor => autor.Length + 1).DefaultIfEmpty(0).Max();

    public static PrefixosDosComentarios Ler(XmlReader leitor, CancellationToken cancellationToken)
    {
        PrefixosDosComentarios prefixos = new();
        leitor.Read();
        while (!leitor.EOF)
        {
            cancellationToken.ThrowIfCancellationRequested();
            prefixos.LerNo(leitor);
        }

        return prefixos;
    }

    /// <summary>
    /// No lugar do autor, o comentário em discussão traz "tc=" e o próprio identificador. Não é nome, e sem ele o Excel
    /// mostraria o comentário duas vezes.
    /// </summary>
    public static string SemNomeDoAutor(string autor) =>
        LigacaoComADiscussao().IsMatch(autor) ? autor : RegraDeAutoria.SemNome(autor);

    public void IrParaOProximo()
    {
        _comentario++;
        _trocado = false;
        string comeco = _comecos[_comentario].ToString();
        _aRetirar = _autores
            .Where(autor => SemNomeDoAutor(autor) != autor && comeco.StartsWith(autor + ":", StringComparison.Ordinal))
            .Select(static autor => autor.Length + 1)
            .DefaultIfEmpty(0)
            .Max();
    }

    /// <summary>Troca o nome do começo do comentário atual, trecho a trecho.</summary>
    public string Trocar(string trecho)
    {
        int retirados = Math.Min(_aRetirar, trecho.Length);
        if (retirados == 0)
        {
            return trecho;
        }

        string inicio = _trocado ? string.Empty : RegraDeAutoria.AutorSemNome + ":";
        _trocado = true;
        _aRetirar -= retirados;

        return inicio + trecho[retirados..];
    }

    private void LerNo(XmlReader leitor)
    {
        switch (EspacosDoOffice.DoExcel.Contains(leitor.NamespaceURI) && leitor.NodeType == XmlNodeType.Element ? leitor.LocalName : null)
        {
            case Autor:
                _autores.Add(leitor.ReadElementContentAsString());
                return;
            case Trecho when _comecos.Count > 0:
                AcrescentarAoComeco(leitor.ReadElementContentAsString());
                return;
            case Comentario:
                _comecos.Add(new StringBuilder());
                break;
        }

        leitor.Read();
    }

    private void AcrescentarAoComeco(string trecho)
    {
        StringBuilder comeco = _comecos[^1];
        comeco.Append(trecho.AsSpan(0, Math.Min(trecho.Length, Math.Max(0, MaiorPrefixo - comeco.Length))));
    }

    [GeneratedRegex(@"^tc=\{[0-9A-F]{8}(-[0-9A-F]{4}){3}-[0-9A-F]{12}\}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex LigacaoComADiscussao();
}
