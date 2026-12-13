namespace Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;

using System.Text.Json.Nodes;

internal static class ProjecaoDePublicacoesPrevistas
{
    public static void Preparar(JsonObject origem, JsonObject congelado)
    {
        if (origem["publicacoesPrevistas"] is JsonArray publicacoes)
        {
            origem["publicacoesPrevistas"] = new JsonArray([.. publicacoes.OfType<JsonObject>()
                .Select(publicacao => SemListaVazia(PrepararPublicacao(publicacao, congelado)))]);
        }
    }

    private static JsonObject PrepararPublicacao(JsonObject publicacao, JsonObject congelado)
    {
        JsonObject copia = (JsonObject)publicacao.DeepClone();
        if (publicacao["atoCodigo"] is { } codigo)
        {
            JsonObject? ato = (congelado["tiposDeAto"] as JsonArray)?.OfType<JsonObject>()
                .FirstOrDefault(item => string.Equals(item["codigo"]?.ToString(), codigo.ToString(), StringComparison.Ordinal));
            if (ato is null)
                throw new DocumentoCongeladoIlegivelException("tipo de ato", "publicacoesPrevistas.atoCodigo");
            ProjecaoDeParte.Transferir(copia, "atoNome", ato["nome"]);
        }
        return BancasCitadas(copia, publicacao);
    }

    // O documento cita as bancas só pela chave: as identidades guardadas no conteúdo congelado não saem, e a banca sem indicação sai sem o campo.
    private static JsonObject BancasCitadas(JsonObject copia, JsonObject publicacao)
    {
        copia.Remove("bancaResponsavelId");
        copia.Remove("bancasQuePublicam");
        if (publicacao["bancaResponsavelChave"] is null)
        {
            copia.Remove("bancaResponsavelChave");
        }

        if (publicacao["bancasQuePublicam"] is JsonArray bancas)
        {
            copia["bancasQuePublicamChaves"] = new JsonArray([.. bancas.OfType<JsonObject>().Select(static banca => banca["chave"]?.DeepClone())]);
        }

        return copia;
    }

    // A lista vazia e a omitida valem o mesmo: a exportação não mostra o campo vazio.
    private static JsonObject SemListaVazia(JsonObject publicacao)
    {
        if (publicacao["bancasQuePublicamChaves"] is JsonArray { Count: 0 })
        {
            publicacao.Remove("bancasQuePublicamChaves");
        }

        return publicacao;
    }
}
