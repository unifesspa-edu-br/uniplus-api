namespace Unifesspa.UniPlus.Contratos.UnitTests.TestSupport;

using System.Text.Json.Nodes;

/// <summary>As operações dos contratos versionados em <c>contracts/openapi.*.json</c>.</summary>
internal static class OperacoesDosContratos
{
    /// <summary>Cada operação, identificada pelo arquivo, pelo verbo e pelo caminho.</summary>
    internal static IEnumerable<(string Identidade, JsonObject Operacao)> Todas() =>
        OpenApiBaselines.Paths().SelectMany(static arquivo =>
            DoDocumento(Path.GetFileName(arquivo), JsonNode.Parse(File.ReadAllText(arquivo))!));

    /// <summary>Se a operação declara o status com o corpo <c>application/problem+json</c>.</summary>
    internal static bool DeclaraProblema(JsonObject operacao, string status) =>
        operacao["responses"]?[status]?["content"]?["application/problem+json"] is not null;

    private static IEnumerable<(string Identidade, JsonObject Operacao)> DoDocumento(string arquivo, JsonNode documento) =>
        documento["paths"]!.AsObject().SelectMany(caminho => caminho.Value!.AsObject()
            .Where(static verbo => verbo.Value is JsonObject)
            .Select(verbo => ($"{arquivo}: {verbo.Key.ToUpperInvariant()} {caminho.Key}", verbo.Value!.AsObject())));
}
