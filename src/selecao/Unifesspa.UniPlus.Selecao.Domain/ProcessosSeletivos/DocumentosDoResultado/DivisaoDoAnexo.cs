namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>
/// Divide um anexo em arquivos, na ordem dos cursos e das linhas. Cada arquivo é preenchido até o limite, e o curso que não cabe no que sobra
/// continua no seguinte. Assim a quantidade de arquivos depende só do total de linhas, e não do tamanho de cada curso.
/// </summary>
public static class DivisaoDoAnexo
{
    /// <summary>
    /// O limite de linhas de cada arquivo da classificação. A linha dela ocupa mais espaço na página que a da lista de espera, e por isso cada
    /// anexo tem o seu limite.
    /// </summary>
    public const int LinhasDaClassificacaoPorArquivo = 2000;

    /// <summary>O limite de linhas de cada arquivo da lista de espera.</summary>
    public const int LinhasDaListaDeEsperaPorArquivo = 5000;

    /// <param name="linhasPorArquivo">O limite do anexo, uma das constantes desta classe.</param>
    /// <returns>A quantidade de arquivos de <see cref="QuantidadeDeArquivos"/>.</returns>
    public static IReadOnlyList<ArquivoDoAnexo<TLinha>> Dividir<TLinha>(IReadOnlyList<CursoNoAnexo<TLinha>> cursos, int linhasPorArquivo)
    {
        ArgumentNullException.ThrowIfNull(cursos);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(linhasPorArquivo);
        List<List<ParteDoCurso<TLinha>>> arquivos = [[]];
        int sobra = linhasPorArquivo;
        foreach (CursoNoAnexo<TLinha> curso in cursos)
        {
            foreach (ParteDoCurso<TLinha> parte in Cortar(curso, sobra, linhasPorArquivo))
                sobra = Acrescentar(arquivos, parte, sobra, linhasPorArquivo);
        }

        return [.. arquivos.Select((partes, indice) => new ArquivoDoAnexo<TLinha>(indice + 1, arquivos.Count, partes))];
    }

    /// <param name="linhas">O total de linhas do anexo, somando todos os cursos.</param>
    /// <param name="limite">O limite do anexo, uma das constantes desta classe.</param>
    /// <returns>Ao menos um arquivo, mesmo sem nenhuma linha.</returns>
    public static int QuantidadeDeArquivos(int linhas, int limite)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(linhas);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limite);
        return linhas == 0 ? 1 : ((linhas - 1) / limite) + 1;
    }

    // A primeira parte ocupa o que sobra no arquivo atual ou, se ele está cheio, começa o seguinte.
    private static IEnumerable<ParteDoCurso<TLinha>> Cortar<TLinha>(CursoNoAnexo<TLinha> curso, int sobra, int linhasPorArquivo)
    {
        int primeira = sobra > 0 ? sobra : linhasPorArquivo;
        if (curso.Linhas.Count <= primeira)
            return [new(curso, 1, 1)];
        TLinha[][] blocos = [[.. curso.Linhas.Take(primeira)], .. curso.Linhas.Skip(primeira).Chunk(linhasPorArquivo)];
        return blocos.Select((bloco, indice) => new ParteDoCurso<TLinha>(curso with { Linhas = bloco }, indice + 1, blocos.Length));
    }

    // Só abre arquivo quando o atual está cheio e ainda há linha: o curso sem linhas fica no arquivo atual.
    private static int Acrescentar<TLinha>(List<List<ParteDoCurso<TLinha>>> arquivos, ParteDoCurso<TLinha> parte, int sobra, int linhasPorArquivo)
    {
        int linhas = parte.Curso.Linhas.Count;
        if (linhas > sobra)
        {
            arquivos.Add([]);
            sobra = linhasPorArquivo;
        }

        arquivos[^1].Add(parte);
        return sobra - linhas;
    }
}
