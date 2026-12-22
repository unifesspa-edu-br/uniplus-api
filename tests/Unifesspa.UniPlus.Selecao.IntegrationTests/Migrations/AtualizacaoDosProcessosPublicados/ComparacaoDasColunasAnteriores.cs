namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json.Nodes;

/// <summary>
/// Compara as linhas de uma tabela antes e depois da atualização pelas colunas que ela já tinha. Coluna antiga alterada
/// ou ausente aparece como diferença; coluna nova fica fora da comparação e se confere à parte.
/// </summary>
internal sealed class ComparacaoDasColunasAnteriores
{
    private readonly HashSet<string> _anteriores;
    private readonly JsonObject[] _depois;

    public ComparacaoDasColunasAnteriores(IEnumerable<string> linhasAntes, IEnumerable<string> linhasDepois)
    {
        JsonObject[] antes = [.. linhasAntes.Select(Ler)];
        _anteriores = antes.SelectMany(static linha => linha.Select(static coluna => coluna.Key)).ToHashSet(StringComparer.Ordinal);
        _depois = [.. linhasDepois.Select(Ler)];
        Antes = Ordenadas(antes);
        Depois = Ordenadas(_depois);
    }

    public IReadOnlyList<string> Antes { get; }

    public IReadOnlyList<string> Depois { get; }

    /// <summary>As colunas criadas pela atualização que alguma linha já existente traz preenchidas.</summary>
    public IReadOnlyList<string> ColunasNovasPreenchidas() =>
        [.. _depois.SelectMany(static linha => linha)
            .Where(coluna => !_anteriores.Contains(coluna.Key) && coluna.Value is not null)
            .Select(static coluna => coluna.Key)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];

    private static JsonObject Ler(string linha) => JsonNode.Parse(linha)!.AsObject();

    private string[] Ordenadas(IEnumerable<JsonObject> linhas) =>
        [.. linhas.Select(SoAsAnteriores).Order(StringComparer.Ordinal)];

    private string SoAsAnteriores(JsonObject linha) =>
        new JsonObject(linha.Where(coluna => _anteriores.Contains(coluna.Key))
            .Select(static coluna => KeyValuePair.Create(coluna.Key, coluna.Value?.DeepClone()))).ToJsonString();
}
