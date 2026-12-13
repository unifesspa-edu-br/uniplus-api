namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

internal static class PosicoesDasInclusoes
{
    internal static OrigemNoDocumento Montar<T>(string lista, IReadOnlyList<(T Item, int Posicao)> adotadas,
        Func<IEnumerable<T>, IOrderedEnumerable<T>> ordem, IReadOnlyList<int>? anteriores) where T : class
    {
        OrigemNoDocumento novas = OrigemNoDocumento.DaLista(lista, adotadas, ordem, []);
        return anteriores is null ? novas : OrigemNoDocumento.DasPosicoes(new Dictionary<string, IReadOnlyList<int>>(StringComparer.Ordinal)
        {
            [lista] = [.. anteriores, .. Enumerable.Range(0, adotadas.Count).Select(i => novas.PosicaoDeOrigem(lista, i))],
        });
    }
}
