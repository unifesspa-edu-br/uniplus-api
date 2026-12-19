namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

internal static class OrdemDasFasesNaRetificacao
{
    internal static IReadOnlyList<int>? Calcular(IReadOnlyList<int?> ordensNaOrdemDoDocumento)
    {
        ArgumentNullException.ThrowIfNull(ordensNaOrdemDoDocumento);
        int[] existentes = [.. ordensNaOrdemDoDocumento.OfType<int>()];
        if (existentes.Zip(existentes.Skip(1), static (a, b) => a >= b).Any(static alterada => alterada)) return null;
        int[] resultado = new int[ordensNaOrdemDoDocumento.Count];
        int? anterior = null;
        for (int i = 0; i < resultado.Length; i++)
        {
            int? ordem = ordensNaOrdemDoDocumento[i];
            resultado[i] = ordem.HasValue && (!anterior.HasValue || ordem.Value > anterior.Value)
                ? ordem.Value : anterior.HasValue ? checked(anterior.Value + 1) : 1;
            anterior = resultado[i];
        }

        return resultado;
    }

}
