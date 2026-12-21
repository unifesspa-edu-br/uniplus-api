namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;

internal static class DecifradorEmParalelo
{
    private const int GrauDeParalelismo = 16;

    public static async Task<TResultado[]> DecifrarAsync<TEntrada, TResultado>(
        IReadOnlyList<TEntrada> cifrados, Func<TEntrada, CancellationToken, Task<TResultado>> decifrar, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cifrados);
        ArgumentNullException.ThrowIfNull(decifrar);
        TResultado[] resultados = new TResultado[cifrados.Count];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, cifrados.Count),
            new ParallelOptions { MaxDegreeOfParallelism = GrauDeParalelismo, CancellationToken = cancellationToken },
            async (indice, ct) => resultados[indice] = await decifrar(cifrados[indice], ct).ConfigureAwait(false)).ConfigureAwait(false);
        return resultados;
    }
}
