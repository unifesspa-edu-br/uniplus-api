namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Uma planilha de uma aba, com a linha de cabeçalhos e as linhas de dados, para impressão em página deitada. Leva só texto puro: a troca dos caracteres especiais é de quem
/// gera o arquivo.
/// </summary>
/// <remarks>
/// As linhas podem trazer nome de pessoa, por isso <see cref="ToString"/> informa só quantidades. Elas são lidas uma a uma, na geração.
/// </remarks>
public sealed record PlanilhaDoResultado
{
    /// <exception cref="ArgumentException">O título ou o nome da aba está em branco, ou não há coluna.</exception>
    public PlanilhaDoResultado(string titulo, string nomeDaAba, IReadOnlyList<ColunaDaPlanilha> colunas, IEnumerable<IReadOnlyList<string>> linhas)
    {
        DocumentoComTabelas.ExigirTextoVisivel(titulo, nameof(titulo));
        DocumentoComTabelas.ExigirTextoVisivel(nomeDaAba, nameof(nomeDaAba));
        ArgumentNullException.ThrowIfNull(colunas);
        ArgumentOutOfRangeException.ThrowIfZero(colunas.Count, nameof(colunas));
        ArgumentNullException.ThrowIfNull(linhas);

        (Titulo, NomeDaAba, Colunas, Linhas) = (titulo, nomeDaAba, [.. colunas], linhas);
    }

    /// <summary>O título que o arquivo informa sobre si; não é uma linha da planilha.</summary>
    public string Titulo { get; }

    public string NomeDaAba { get; }

    public IReadOnlyList<ColunaDaPlanilha> Colunas { get; }

    /// <summary>Uma célula por coluna em cada linha.</summary>
    public IEnumerable<IReadOnlyList<string>> Linhas { get; }

    public override string ToString() => $"{nameof(PlanilhaDoResultado)} com {Colunas.Count} coluna(s)";
}
