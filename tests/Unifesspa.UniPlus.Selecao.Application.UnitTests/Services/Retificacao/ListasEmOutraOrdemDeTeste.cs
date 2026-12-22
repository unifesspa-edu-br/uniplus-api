namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

/// <summary>Escreve em ordem inversa todas as listas do arquivo em que a ordem não conta; as que têm a ordem conferida ficam como estão.</summary>
internal static class ListasEmOutraOrdemDeTeste
{
    internal static JsonObject Inverter(JsonObject documento) => Invertido(documento, string.Empty)!.AsObject();

    private static JsonNode? Invertido(JsonNode? no, string ponteiro) => no switch
    {
        JsonObject objeto => new JsonObject(objeto.Select(propriedade => KeyValuePair.Create(propriedade.Key, Invertido(propriedade.Value, $"{ponteiro}/{propriedade.Key}")))),
        JsonArray itens when ListasSemPosicaoNoRegistro.Em(ponteiro) is { OrdemConferidaPor: null } => new JsonArray([.. Itens(itens, ponteiro).Reverse()]),
        JsonArray itens => new JsonArray([.. Itens(itens, ponteiro)]),
        _ => no?.DeepClone(),
    };

    private static IEnumerable<JsonNode?> Itens(JsonArray itens, string ponteiro) => itens.Select((item, posicao) => Invertido(item, $"{ponteiro}/{posicao}"));
}
