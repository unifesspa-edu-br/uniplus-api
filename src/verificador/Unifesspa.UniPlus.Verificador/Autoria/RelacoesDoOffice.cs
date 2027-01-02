namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>Uma ligação declarada no pacote do Office, de uma parte para outra ou para fora do documento.</summary>
/// <param name="DeclaradaEm">A parte <c>.rels</c> que traz a relação.</param>
/// <param name="Tipo">O endereço do tipo; o começo muda entre o formato de transição e o estrito, e o fim não.</param>
/// <param name="ParteDeDestino">A parte ligada; nula quando o destino é externo ou não existe no pacote.</param>
internal sealed record RelacaoDoPacote(string DeclaradaEm, string Id, string Tipo, string Destino, bool Externa, string? ParteDeDestino)
{
    public bool EDoTipo(string fimDoTipo) => Tipo.EndsWith(fimDoTipo, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Lê as relações do pacote e acha as partes que ficam sem uso quando outras saem.</summary>
internal sealed class RelacoesDoOffice
{
    public const string Extensao = ".rels";

    private const string PastaDasRelacoes = "_rels/";
    private const string Espaco = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static readonly Uri RaizDoPacote = new("pacote:///");

    private readonly CancellationToken _cancelamento;
    private readonly Dictionary<string, string> _partePorCaminho = new(StringComparer.OrdinalIgnoreCase);

    public static readonly NomeXml Raiz = new(Espaco, "Relationships");
    public static readonly NomeXml Relacao = new(Espaco, "Relationship");

    /// <exception cref="AutoriaNaoRetiradaException">Quando duas partes têm o mesmo caminho ou alguma relação não pode ser lida.</exception>
    public RelacoesDoOffice(PacoteDoDocumento pacote)
    {
        _cancelamento = pacote.Cancelamento;
        foreach (ParteDoPacote parte in pacote.Partes)
        {
            // Dois nomes com o mesmo caminho: uma das partes ficaria sem exame.
            Exigir(_partePorCaminho.TryAdd(Caminho(string.Empty, parte.Nome), parte.Nome), EstruturaInvalida);
        }

        Todas = [.. pacote.Partes.Where(static parte => parte.TemExtensao(Extensao)).SelectMany(parte => Ler(pacote, parte.Nome))];
    }

    public IReadOnlyList<RelacaoDoPacote> Todas { get; }

    /// <summary>Acrescenta às partes retiradas as relações delas e as partes que só elas usavam.</summary>
    public HashSet<string> ComAsDependentes(IEnumerable<string> retiradas)
    {
        HashSet<string> todas = new(retiradas, StringComparer.OrdinalIgnoreCase);
        int antes;
        do
        {
            _cancelamento.ThrowIfCancellationRequested();
            antes = todas.Count;
            todas.UnionWith(Todas.Where(relacao => todas.Contains(Origem(relacao.DeclaradaEm))).Select(static relacao => relacao.DeclaradaEm));
            todas.UnionWith(UsadasSoPor(todas));
        }
        while (todas.Count > antes);

        return todas;
    }

    private IEnumerable<string> UsadasSoPor(HashSet<string> retiradas) =>
        Todas
            .Where(static relacao => relacao.ParteDeDestino is not null)
            .GroupBy(static relacao => relacao.ParteDeDestino!, StringComparer.OrdinalIgnoreCase)
            .Where(usos => usos.All(relacao => retiradas.Contains(relacao.DeclaradaEm)))
            .Select(static usos => usos.Key);

    private static string Pasta(string relacoes) => relacoes[..InicioDaPastaDasRelacoes(relacoes)];

    // "word/_rels/document.xml.rels" declara as relações de "word/document.xml".
    private static string Origem(string relacoes) =>
        Pasta(relacoes) + relacoes[(InicioDaPastaDasRelacoes(relacoes) + PastaDasRelacoes.Length)..^Extensao.Length];

    private static int InicioDaPastaDasRelacoes(string relacoes)
    {
        int inicio = relacoes.LastIndexOf(PastaDasRelacoes, StringComparison.OrdinalIgnoreCase);
        Exigir(inicio >= 0, EstruturaInvalida);

        return inicio;
    }

    private static string Caminho(string pasta, string destino)
    {
        Uri? caminho = null;
        Exigir(Uri.TryCreate(RaizDoPacote, pasta, out Uri? origem) && Uri.TryCreate(origem, destino, out caminho), EstruturaInvalida);

        return Uri.UnescapeDataString(caminho!.AbsolutePath);
    }

    private IEnumerable<RelacaoDoPacote> Ler(PacoteDoDocumento pacote, string relacoes)
    {
        using XmlReader leitor = pacote.LerXml(relacoes);
        while (leitor.ReadToFollowing(Relacao.Local, Relacao.Espaco))
        {
            yield return LerRelacao(leitor, relacoes);
        }
    }

    private RelacaoDoPacote LerRelacao(XmlReader leitor, string relacoes)
    {
        string destino = leitor.GetAttribute("Target") ?? string.Empty;
        bool externa = string.Equals(leitor.GetAttribute("TargetMode"), "External", StringComparison.OrdinalIgnoreCase);
        string? parte = externa ? null : _partePorCaminho.GetValueOrDefault(Caminho(Pasta(relacoes), destino));

        return new RelacaoDoPacote(
            relacoes, leitor.GetAttribute("Id") ?? string.Empty, leitor.GetAttribute("Type") ?? string.Empty, destino, externa, parte);
    }
}
