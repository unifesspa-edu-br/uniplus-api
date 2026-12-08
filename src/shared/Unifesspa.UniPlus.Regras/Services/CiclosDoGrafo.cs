namespace Unifesspa.UniPlus.Regras.Services;

/// <summary>Busca ciclos em grupos independentes de dependência mútua.</summary>
public static class CiclosDoGrafo
{
    public static IReadOnlyList<IReadOnlyList<string>> Independentes(IReadOnlyDictionary<string, IReadOnlyCollection<string>> citacoes)
    {
        ArgumentNullException.ThrowIfNull(citacoes);
        Dictionary<string, IReadOnlyCollection<string>> restantes = new(citacoes, StringComparer.Ordinal);
        List<IReadOnlyList<string>> ciclos = [];
        while (GrafoDeDados.DetectarCiclo(restantes) is { } ciclo)
        {
            ciclos.Add(ciclo);
            RetirarOGrupoDe(restantes, ciclo[0]);
        }

        return ciclos;
    }

    private static void RetirarOGrupoDe(Dictionary<string, IReadOnlyCollection<string>> restantes, string no)
    {
        Dictionary<string, IReadOnlyCollection<string>> alcancados = SubgrafoAlcancadoPor(restantes, no);
        // Retirar durante a busca cortaria caminhos entre as partes do grupo.
        string[] grupo = [.. alcancados.Keys.Where(parte => SubgrafoAlcancadoPor(restantes, parte).ContainsKey(no))];
        foreach (string parte in grupo)
        {
            restantes.Remove(parte);
        }
    }

    public static Dictionary<string, IReadOnlyCollection<string>> SubgrafoAlcancadoPor(IReadOnlyDictionary<string, IReadOnlyCollection<string>> dependencias, string origem)
    {
        ArgumentNullException.ThrowIfNull(dependencias);
        ArgumentNullException.ThrowIfNull(origem);
        Dictionary<string, IReadOnlyCollection<string>> alcancado = new(StringComparer.Ordinal);
        Stack<string> pendentes = new([origem]);
        while (pendentes.TryPop(out string? dado))
        {
            if (dependencias.TryGetValue(dado, out IReadOnlyCollection<string>? citados) && alcancado.TryAdd(dado, citados))
            {
                citados.ToList().ForEach(pendentes.Push);
            }
        }

        return alcancado;
    }
}
