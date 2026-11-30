namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;

internal static class ProjecaoDeParte
{
    public static JsonObject? CopiarObjeto(JsonObject congelado, string nome, FormaDoNo forma) =>
        congelado[nome] is JsonObject objeto ? CopiaPeloEsquema.Copiar(objeto, forma) : null;

    public static void TraduzirReferenciaDeFase(JsonNode? referencia, ChavesDoDocumentoCongelado chaves)
    {
        if (referencia is JsonObject objeto && objeto["faseId"] is { } identificador)
        {
            objeto["faseChave"] = chaves.Fase(identificador.ToString());
        }
    }

    public static void Transferir(JsonObject destino, string nomeDestino, JsonNode? valor)
    {
        if (valor is not null)
        {
            destino[nomeDestino] = valor.DeepClone();
        }
    }

    public static void Juntar(JsonObject destino, string nomeDestino, JsonObject? valor)
    {
        if (valor is null)
        {
            return;
        }

        JsonObject junto = destino[nomeDestino] as JsonObject ?? [];
        foreach ((string nome, JsonNode? item) in valor)
        {
            junto[nome] = item?.DeepClone();
        }

        destino[nomeDestino] = junto;
    }
}
