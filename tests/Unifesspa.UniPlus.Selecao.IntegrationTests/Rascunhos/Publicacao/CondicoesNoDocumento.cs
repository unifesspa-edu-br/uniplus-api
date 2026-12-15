namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Text.Json.Nodes;

internal static class CondicoesNoDocumento
{
    internal static JsonArray ParaItens(JsonArray itens)
    {
        JsonArray copia = itens.DeepClone().AsArray();
        foreach (JsonNode? item in copia)
            foreach (JsonNode? alternativa in item!["condicoes"]?.AsArray() ?? [])
                foreach (JsonNode? condicao in alternativa!.AsArray())
                    ParaCondicaoDoDocumento(condicao!.AsObject());
        return copia;
    }

    private static void ParaCondicaoDoDocumento(JsonObject condicao)
    {
        condicao["codigoDoDado"] = condicao["dado"]!.DeepClone();
        condicao.Remove("dado");
    }
}
