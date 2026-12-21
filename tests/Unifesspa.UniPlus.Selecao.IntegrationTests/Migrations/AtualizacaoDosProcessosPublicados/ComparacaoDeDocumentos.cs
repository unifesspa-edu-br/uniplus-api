namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

internal static class ComparacaoDeDocumentos
{
    internal static JsonNode? SemRotulos(JsonNode? node, bool ignorarHash = false) => node switch
    {
        JsonObject objeto => new JsonObject(objeto.Where(p => !p.Key.EndsWith("Rotulo", StringComparison.Ordinal) && (!ignorarHash || p.Key != "hash"))
            .Select(p => KeyValuePair.Create(p.Key, SemRotulos(p.Value, ignorarHash)))),
        JsonArray array => new JsonArray([.. array.Select(item => SemRotulos(item, ignorarHash))]),
        _ => node?.DeepClone(),
    };
}
