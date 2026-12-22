namespace Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;

using System.Text.Json.Nodes;

using DocumentoDaConfiguracao;

using Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// Os requisitos do arquivo que a exigência mantida herdou do tipo de documento. A versão publicada grava o valor herdado, e o
/// documento que o omite continua a valer com ele: a omissão conserva o que a versão gravou, sem ler o cadastro de novo.
/// </summary>
internal static class RequisitosHerdadosDaExigencia
{
    private static readonly string[] Requisitos = ["tamanhoMaximoBytes", "formatosPermitidos"];

    // A versão publicada grava só o valor, e não que ele foi herdado.
    private static readonly string[] MarcasDaHeranca = ["tamanhoHerdado", "formatosHerdados"];

    /// <summary>Completa cada exigência mantida do documento enviado com os requisitos que ele omitiu e a versão base gravou.</summary>
    public static void Completar(JsonObject enviado, JsonObject daBase)
    {
        Dictionary<string, JsonObject> gravadas = Exigencias(daBase)
            .GroupBy(static exigencia => exigencia.Chave, StringComparer.Ordinal)
            .ToDictionary(static grupo => grupo.Key, static grupo => grupo.First().Exigencia, StringComparer.Ordinal);
        foreach ((string chave, JsonObject exigencia) in Exigencias(enviado))
        {
            if (gravadas.TryGetValue(chave, out JsonObject? gravada)) CompletarExigencia(exigencia, gravada);
        }
    }

    private static void CompletarExigencia(JsonObject exigencia, JsonObject gravada)
    {
        foreach (string omitido in Requisitos.Where(requisito => exigencia[requisito] is null))
        {
            exigencia[omitido] = gravada[omitido]?.DeepClone();
        }

        foreach (string marca in MarcasDaHeranca)
        {
            exigencia.Remove(marca);
        }
    }

    private static IEnumerable<(string Chave, JsonObject Exigencia)> Exigencias(JsonObject documento) =>
        from exigencia in (PonteiroJson.Resolver(documento, AlteracoesDoDocumento.PonteiroDasExigencias) as JsonArray ?? []).OfType<JsonObject>()
        let chave = exigencia["chave"] is JsonValue valor && valor.TryGetValue(out string? texto) ? texto : null
        where chave is not null
        select (chave, exigencia);
}
