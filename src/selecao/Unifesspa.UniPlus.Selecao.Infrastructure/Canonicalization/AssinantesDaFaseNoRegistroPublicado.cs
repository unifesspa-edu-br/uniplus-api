namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json.Nodes;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;

internal static class AssinantesDaFaseNoRegistroPublicado
{
    internal const string Chave = "assinantes";

    internal static string[] DaFase(string versao, JsonObject fase) =>
        VersoesDoEnvelope.GuardaOsAssinantesDaFase(versao) && fase.ContainsKey(Chave) ? [Chave] : [];

    internal static void Escrever(JsonObject fase, AssinantesDaFase? assinantes)
    {
        if (assinantes is not null)
        {
            fase[Chave] = new JsonArray([.. assinantes.Codigos.Select(static codigo => (JsonNode?)JsonValue.Create(codigo))]);
        }
    }

    internal static IReadOnlyList<string>? Ler(LeitorEnvelope leitor, JsonObject fase, string caminho)
    {
        if (leitor.Falhou || !fase.ContainsKey(Chave)) return null;
        JsonArray lista = leitor.Array(fase, Chave, caminho);
        if (leitor.Falhou) return null;
        if (lista.Count == 0)
            return leitor.Malformado<IReadOnlyList<string>?>($"{caminho}.{Chave}", "a lista deve conter ao menos um código; sem lista, a chave é omitida.");
        return LerCodigos(leitor, lista, $"{caminho}.{Chave}");
    }

    private static List<string> LerCodigos(LeitorEnvelope leitor, JsonArray lista, string caminho)
    {
        List<string> codigos = [];
        for (int indice = 0; !leitor.Falhou && indice < lista.Count; indice++)
        {
            string? codigo = LerCodigo(leitor, lista[indice], $"{caminho}[{indice}]");
            if (codigo is not null) codigos.Add(codigo);
        }
        return codigos;
    }

    private static string? LerCodigo(LeitorEnvelope leitor, JsonNode? item, string caminho)
    {
        if (item is JsonValue valor && valor.TryGetValue(out string? codigo)
            && !string.IsNullOrWhiteSpace(codigo) && codigo == codigo.Trim()) return codigo;
        return leitor.Malformado<string?>(caminho, "esperado um código de texto, sem espaços nas pontas.");
    }

    internal static bool EhOCampoDosAssinantes(JsonArray lista) =>
        lista.Parent is JsonObject fase && ReferenceEquals(fase[Chave], lista) && EhFaseDoCronograma(fase);

    private static bool EhFaseDoCronograma(JsonObject fase) =>
        fase.Parent is JsonArray fases && fases.Parent is JsonObject cronograma
        && ReferenceEquals(cronograma["fases"], fases) && EhOCronogramaDoRegistroPublicado(cronograma);

    private static bool EhOCronogramaDoRegistroPublicado(JsonObject cronograma) =>
        cronograma.Parent is JsonObject registro && registro.Parent is null && ReferenceEquals(registro["cronogramaFases"], cronograma);
}
