namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

internal static class ProjecaoDeFormularios
{
    public static JsonNode? Projetar(JsonObject congelado, FormaDoNo formaDaParte, ChavesDoDocumentoCongelado chaves)
    {
        if (congelado["formularios"] is not JsonArray formularios)
        {
            return null;
        }
        return new JsonArray([.. formularios.OfType<JsonObject>().Select(formulario =>
            (JsonNode)CopiaPeloEsquema.Copiar(Preparar(formulario, congelado, chaves), formaDaParte.Itens!))]);
    }
    private static JsonObject Preparar(JsonObject formulario, JsonObject congelado, ChavesDoDocumentoCongelado chaves)
    {
        JsonObject origem = (JsonObject)formulario.DeepClone();
        if (formulario["faseId"] is { } fase)
        {
            origem["faseChave"] = chaves.Fase(fase.ToString());
        }
        TransferirParaOsNomesDoEsquema(origem, formulario);
        origem["itens"] = DoFormulario(congelado["dadosDosFormularios"] as JsonArray, formulario);
        origem["grupos"] = DoFormulario(congelado["gruposDosFormularios"] as JsonArray, formulario);
        return origem;
    }
    private static void TransferirParaOsNomesDoEsquema(JsonObject origem, JsonObject formulario)
    {
        ProjecaoDeParte.Transferir(origem, "modeloOrigemCodigo", formulario["modeloOrigem"]?["codigo"]);
        ProjecaoDeParte.Transferir(origem, "modeloOrigemNome", formulario["modeloOrigem"]?["nome"]);
        ProjecaoDeParte.Transferir(origem, "consequenciaDaFaltaDeEnvioRotulo", formulario["contexto"]?["consequenciaDaFaltaDeEnvioRotulo"]);
    }
    private static JsonArray DoFormulario(JsonArray? itens, JsonObject formulario) => new([.. (itens ?? []).OfType<JsonObject>()
        .Where(item => item["formularioCodigo"]?.ToString() == formulario["codigo"]?.ToString())
        .OrderBy(item => item["ordem"]?.GetValue<int>()).Select(item => item.DeepClone())]);
}
