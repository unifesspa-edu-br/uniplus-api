namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

internal static class CodigosCitadosNoDocumento
{
    internal static HashSet<string> Ler(JsonElement documento, params string[] propriedades)
    {
        HashSet<string> codigos = [];
        Recolher(documento, propriedades, codigos);
        return codigos;
    }

    private static void Recolher(JsonElement elemento, string[] nomes, HashSet<string> codigos)
    {
        if (elemento.ValueKind == JsonValueKind.Array)
            foreach (JsonElement item in elemento.EnumerateArray()) Recolher(item, nomes, codigos);
        if (elemento.ValueKind != JsonValueKind.Object) return;
        foreach (JsonProperty propriedade in elemento.EnumerateObject())
        {
            if (nomes.Contains(propriedade.Name, StringComparer.Ordinal) && propriedade.Value.ValueKind == JsonValueKind.String)
                codigos.Add(propriedade.Value.GetString()!);
            Recolher(propriedade.Value, nomes, codigos);
        }
    }
}
