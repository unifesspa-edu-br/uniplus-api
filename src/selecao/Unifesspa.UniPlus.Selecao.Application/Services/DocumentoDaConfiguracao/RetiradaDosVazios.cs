namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

using System.Text.Json.Nodes;

/// <summary>Retira propriedades vazias depois de percorrer seus descendentes, preservando elementos de lista.</summary>
internal static class RetiradaDosVazios
{
    public static void Retirar(IReadOnlyList<NoDoDocumento> nos)
    {
        foreach (NoDoDocumento no in nos.Reverse().Where(static no => no.Valor is JsonObject))
        {
            JsonObject objeto = (JsonObject)no.Valor;
            string[] vazios = [.. objeto.Where(propriedade => no.Forma.Propriedades.ContainsKey(propriedade.Key) && Vazio(propriedade.Value))
                .Select(static propriedade => propriedade.Key)];
            foreach (string nome in vazios)
            {
                objeto.Remove(nome);
            }
        }
    }

    private static bool Vazio(JsonNode? valor) => valor is null or JsonObject { Count: 0 } or JsonArray { Count: 0 };
}
