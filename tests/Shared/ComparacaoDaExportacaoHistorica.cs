namespace Unifesspa.UniPlus.Testes.Compartilhado;

using System.Text.Json.Nodes;

internal static class ComparacaoDaExportacaoHistorica
{
    internal static void Comparar(string caminho, JsonNode? original, JsonNode? atual, List<string> diferencas)
    {
        if (original is JsonObject o && atual is JsonObject a)
        {
            CompararObjeto(caminho, o, a, diferencas);
        }
        else if (original is JsonArray lo && atual is JsonArray la && lo.Count == la.Count)
        {
            CompararLista(caminho, lo, la, diferencas);
        }
        else if (!JsonNode.DeepEquals(original, atual))
        {
            diferencas.Add($"{caminho}: original={original?.ToJsonString() ?? "ausente"} atual={atual?.ToJsonString() ?? "ausente"}");
        }
    }

    private static void CompararObjeto(string caminho, JsonObject original, JsonObject atual, List<string> diferencas)
    {
        foreach (string chave in original.Select(p => p.Key).Union(atual.Select(p => p.Key)).Distinct(StringComparer.Ordinal))
        {
            if (!atual.ContainsKey(chave) && Vazio(original[chave]))
            {
                continue;
            }

            Comparar($"{caminho}.{chave}", original[chave], atual[chave], diferencas);
        }
    }

    private static bool Vazio(JsonNode? valor) => valor switch
    {
        null => true,
        JsonArray lista => lista.Count == 0,
        JsonObject objeto => objeto.All(static propriedade => Vazio(propriedade.Value)),
        _ => false,
    };

    private static void CompararLista(string caminho, JsonArray original, JsonArray atual, List<string> diferencas)
    {
        for (int i = 0; i < original.Count; i++)
        {
            Comparar($"{caminho}[{i}]", original[i], atual[i], diferencas);
        }
    }
}
