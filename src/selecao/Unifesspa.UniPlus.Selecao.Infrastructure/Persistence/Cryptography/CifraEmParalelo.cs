namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

/// <summary>
/// Faz várias chamadas de cifra ou de decifra ao mesmo tempo, com um limite, porque cada uma vai ao serviço de chaves. Os resultados
/// saem na ordem das entradas; a primeira falha cancela as demais e nenhum resultado é devolvido.
/// </summary>
internal static class CifraEmParalelo
{
    private const int GrauDeParalelismo = 16;

    public static async Task<TResultado[]> ExecutarAsync<TEntrada, TResultado>(
        IReadOnlyList<TEntrada> entradas, Func<TEntrada, CancellationToken, Task<TResultado>> operacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entradas);
        ArgumentNullException.ThrowIfNull(operacao);
        TResultado[] resultados = new TResultado[entradas.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, entradas.Count),
            new ParallelOptions { MaxDegreeOfParallelism = GrauDeParalelismo, CancellationToken = cancellationToken },
            async (indice, ct) => resultados[indice] = await operacao(entradas[indice], ct).ConfigureAwait(false)).ConfigureAwait(false);
        return resultados;
    }
}
