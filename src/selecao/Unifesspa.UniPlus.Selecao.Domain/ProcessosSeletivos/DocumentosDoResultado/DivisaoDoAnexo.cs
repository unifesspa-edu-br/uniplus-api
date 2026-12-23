namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Divide um anexo em arquivos, na ordem dos cursos e das linhas. Cursos seguidos dividem um arquivo enquanto couberem; o curso maior que
/// um arquivo começa um arquivo próprio e é cortado em partes, e os seguintes ocupam o que sobra na última.
/// </summary>
public static class DivisaoDoAnexo
{
    public const int LinhasPorArquivo = 5000;

    /// <returns>Ao menos um arquivo, mesmo sem nenhuma linha.</returns>
    public static IReadOnlyList<ArquivoDoAnexo<TLinha>> Dividir<TLinha>(IReadOnlyList<CursoNoAnexo<TLinha>> cursos)
    {
        ArgumentNullException.ThrowIfNull(cursos);
        List<List<ParteDoCurso<TLinha>>> arquivos = [[]];
        foreach (ParteDoCurso<TLinha> parte in cursos.SelectMany(Cortar))
        {
            if (PedeOutroArquivo(arquivos[^1], parte))
                arquivos.Add([]);
            arquivos[^1].Add(parte);
        }

        return [.. arquivos.Select((partes, indice) => new ArquivoDoAnexo<TLinha>(indice + 1, arquivos.Count, partes))];
    }

    private static IEnumerable<ParteDoCurso<TLinha>> Cortar<TLinha>(CursoNoAnexo<TLinha> curso)
    {
        if (curso.Linhas.Count <= LinhasPorArquivo)
            return [new(curso, 1, 1)];
        TLinha[][] blocos = [.. curso.Linhas.Chunk(LinhasPorArquivo)];
        return blocos.Select((bloco, indice) => new ParteDoCurso<TLinha>(curso with { Linhas = bloco }, indice + 1, blocos.Length));
    }

    // As partes seguintes de um curso cortado abrem arquivo porque a anterior está cheia.
    private static bool PedeOutroArquivo<TLinha>(List<ParteDoCurso<TLinha>> arquivo, ParteDoCurso<TLinha> parte) =>
        arquivo.Count > 0
        && (arquivo.Sum(static outra => outra.Curso.Linhas.Count) + parte.Curso.Linhas.Count > LinhasPorArquivo
            || parte is { Total: > 1, Numero: 1 });
}
