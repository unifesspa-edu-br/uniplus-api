namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;
using System.Text.Json.Nodes;

internal static class ChavesDaHomologacao
{
    internal static string Nova(JsonObject documento, string anterior)
    {
        string baseDaChave = anterior + "_nova";
        string proposta = baseDaChave;
        int numero = 2;
        while (documento.ToJsonString().Contains(JsonSerializer.Serialize(proposta), StringComparison.Ordinal))
            proposta = baseDaChave + numero++;
        return proposta;
    }

    internal static void Renovar(JsonObject documento, JsonNode fase, string anterior, string nova)
    {
        Dictionary<string, string> trocas = new(StringComparer.Ordinal) { [anterior] = nova };
        RenovarBancas(documento, fase["bancasRequeridas"]?.AsArray(), trocas);
        foreach (JsonNode etapa in documento["etapas"]!.AsArray().Where(e => e?["faseChave"]?.GetValue<string>() == nova)!)
        {
            RenovarChave(documento, etapa, trocas);
            RenovarBancas(documento, etapa["bancas"]?.AsArray(), trocas);
        }
        AtualizarReferencias(documento, trocas);
    }

    private static void RenovarBancas(JsonObject documento, JsonArray? bancas, Dictionary<string, string> trocas)
    {
        foreach (JsonNode? banca in bancas ?? []) RenovarChave(documento, banca!, trocas);
    }

    private static void RenovarChave(JsonObject documento, JsonNode item, Dictionary<string, string> trocas)
    {
        string anterior = item["chave"]!.GetValue<string>();
        string nova = Nova(documento, anterior);
        item["chave"] = nova;
        trocas.Add(anterior, nova);
    }

    private static void AtualizarReferencias(JsonNode no, Dictionary<string, string> trocas)
    {
        if (no is JsonObject objeto)
            foreach ((string nome, JsonNode? valor) in objeto.ToArray()) AtualizarCampo(objeto, nome, valor, trocas);
        else if (no is JsonArray lista)
            foreach (JsonNode item in lista.OfType<JsonNode>()) AtualizarReferencias(item, trocas);
    }

    private static void AtualizarCampo(JsonObject objeto, string nome, JsonNode? valor, Dictionary<string, string> trocas)
    {
        if (nome is "faseChave" or "etapaChave" or "faseProdutoraChave" or "etapaProdutoraChave" or "etapaDePreAnaliseChave" or "bancaResponsavelChave"
            && valor is JsonValue texto && texto.TryGetValue(out string? chave) && chave is not null && trocas.TryGetValue(chave, out string? nova))
            objeto[nome] = nova;
        else if (nome == "bancasQuePublicamChaves" && valor is JsonArray bancas)
            AtualizarLista(bancas, trocas);
        else if (valor is JsonObject or JsonArray) AtualizarReferencias(valor, trocas);
    }

    private static void AtualizarLista(JsonArray lista, Dictionary<string, string> trocas)
    {
        for (int i = 0; i < lista.Count; i++)
            if (lista[i] is JsonValue valor && valor.TryGetValue(out string? chave) && chave is not null && trocas.TryGetValue(chave, out string? nova))
                lista[i] = nova;
    }
}
