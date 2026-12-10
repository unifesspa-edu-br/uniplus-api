namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

internal sealed record PartesJaPublicadas(IReadOnlyDictionary<string, IReadOnlyDictionary<string, JsonNode?>> Listas)
{
    public static PartesJaPublicadas Nenhuma { get; } = new(new Dictionary<string, IReadOnlyDictionary<string, JsonNode?>>(StringComparer.Ordinal));

    public JsonNode? Obter(string lista, string chave) =>
        Listas.TryGetValue(lista, out IReadOnlyDictionary<string, JsonNode?>? partes) ? partes.GetValueOrDefault(chave) : null;
}
