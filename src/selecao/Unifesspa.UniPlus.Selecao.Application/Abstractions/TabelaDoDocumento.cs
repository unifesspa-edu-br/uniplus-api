namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Uma tabela com legenda, um cabeçalho por coluna e as linhas. Toda célula tem texto: quando o dado não existe, quem
/// monta a tabela escreve «Não se aplica».
/// </summary>
public sealed record TabelaDoDocumento
{
    /// <exception cref="ArgumentException">
    /// Não há cabeçalho, algum texto está em branco ou alguma linha não tem uma célula por cabeçalho.
    /// </exception>
    public TabelaDoDocumento(
        string legenda, IReadOnlyList<string> cabecalhos, IReadOnlyList<IReadOnlyList<string>> linhas)
    {
        DocumentoComTabelas.ExigirTextoVisivel(legenda, nameof(legenda));
        ExigirCabecalhos(cabecalhos);
        ExigirLinhas(linhas, cabecalhos.Count);

        Legenda = legenda;
        Cabecalhos = [.. cabecalhos];
        Linhas = [.. linhas.Select(static linha => (IReadOnlyList<string>)[.. linha])];
    }

    public string Legenda { get; }

    public IReadOnlyList<string> Cabecalhos { get; }

    public IReadOnlyList<IReadOnlyList<string>> Linhas { get; }

    public override string ToString() =>
        $"{nameof(TabelaDoDocumento)} com {Cabecalhos.Count} coluna(s) e {Linhas.Count} linha(s)";

    private static void ExigirCabecalhos(IReadOnlyList<string> cabecalhos)
    {
        ArgumentNullException.ThrowIfNull(cabecalhos);

        if (cabecalhos.Count == 0)
        {
            throw new ArgumentException("A tabela precisa de ao menos um cabeçalho.", nameof(cabecalhos));
        }

        foreach (string cabecalho in cabecalhos)
        {
            DocumentoComTabelas.ExigirTextoVisivel(cabecalho, nameof(cabecalhos));
        }
    }

    private static void ExigirLinhas(IReadOnlyList<IReadOnlyList<string>> linhas, int colunas)
    {
        ArgumentNullException.ThrowIfNull(linhas);

        if (linhas.Any(linha => linha is null || linha.Count != colunas))
        {
            throw new ArgumentException("Toda linha da tabela precisa ter uma célula por cabeçalho.", nameof(linhas));
        }

        foreach (string celula in linhas.SelectMany(static linha => linha))
        {
            DocumentoComTabelas.ExigirTextoVisivel(celula, nameof(linhas));
        }
    }
}
