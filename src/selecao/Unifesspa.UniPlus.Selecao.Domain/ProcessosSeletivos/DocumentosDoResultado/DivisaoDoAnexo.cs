namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Divide um anexo em arquivos, na ordem dos cursos e das linhas. Cursos seguidos dividem um arquivo enquanto couberem; o curso maior que
/// um arquivo começa um arquivo próprio e é cortado em partes, e os seguintes ocupam o que sobra na última.
/// </summary>
public static class DivisaoDoAnexo
{
    /// <summary>
    /// O limite de linhas de cada arquivo da classificação. A linha dela ocupa mais espaço na página que a da lista de espera, e por isso cada
    /// anexo tem o seu limite.
    /// </summary>
    public const int LinhasDaClassificacaoPorArquivo = 5000;

    /// <summary>O limite de linhas de cada arquivo da lista de espera.</summary>
    public const int LinhasDaListaDeEsperaPorArquivo = 5000;

    /// <param name="linhasPorArquivo">O limite do anexo, uma das constantes desta classe.</param>
    /// <returns>Ao menos um arquivo, mesmo sem nenhuma linha.</returns>
    public static IReadOnlyList<ArquivoDoAnexo<TLinha>> Dividir<TLinha>(IReadOnlyList<CursoNoAnexo<TLinha>> cursos, int linhasPorArquivo)
    {
        ArgumentNullException.ThrowIfNull(cursos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(linhasPorArquivo);
        List<List<ParteDoCurso<TLinha>>> arquivos = [[]];
        foreach (ParteDoCurso<TLinha> parte in cursos.SelectMany(curso => Cortar(curso, linhasPorArquivo)))
        {
            if (PedeOutroArquivo(arquivos[^1], parte, linhasPorArquivo))
                arquivos.Add([]);
            arquivos[^1].Add(parte);
        }

        return [.. arquivos.Select((partes, indice) => new ArquivoDoAnexo<TLinha>(indice + 1, arquivos.Count, partes))];
    }

    private static IEnumerable<ParteDoCurso<TLinha>> Cortar<TLinha>(CursoNoAnexo<TLinha> curso, int linhasPorArquivo)
    {
        if (curso.Linhas.Count <= linhasPorArquivo)
            return [new(curso, 1, 1)];
        TLinha[][] blocos = [.. curso.Linhas.Chunk(linhasPorArquivo)];
        return blocos.Select((bloco, indice) => new ParteDoCurso<TLinha>(curso with { Linhas = bloco }, indice + 1, blocos.Length));
    }

    // As partes seguintes de um curso cortado abrem arquivo porque a anterior está cheia.
    private static bool PedeOutroArquivo<TLinha>(List<ParteDoCurso<TLinha>> arquivo, ParteDoCurso<TLinha> parte, int linhasPorArquivo) =>
        arquivo.Count > 0
        && (arquivo.Sum(static outra => outra.Curso.Linhas.Count) + parte.Curso.Linhas.Count > linhasPorArquivo
            || parte is { Total: > 1, Numero: 1 });
}
