namespace Unifesspa.UniPlus.Regras.ValueObjects;

using System.Text.Json;

/// <summary>
/// Os dados do catálogo que a configuração do processo usa — coletados, derivados por regra ou
/// citados por condição — e os valores que as condições citam ou que as regras de derivação
/// contribuem. É o que conta como vínculo
/// existente quando o catálogo desativa um dado ou um valor: desativar recusa só vínculo novo
/// (ADR-0136).
/// </summary>
public sealed record VinculosDeDados(IReadOnlySet<string> Dados, IReadOnlySet<(string Dado, string Valor)> Valores)
{
    public static VinculosDeDados Unir(IEnumerable<VinculosDeDados> partes)
    {
        ArgumentNullException.ThrowIfNull(partes);
        VinculosDeDados[] todas = [.. partes];
        return new VinculosDeDados(
            todas.SelectMany(static p => p.Dados).ToHashSet(StringComparer.Ordinal),
            todas.SelectMany(static p => p.Valores).ToHashSet());
    }

    /// <summary>
    /// Os vínculos dos dados dados, das condições e dos valores contribuídos: cada condição vincula
    /// o dado que cita e o valor (ou cada valor da lista) que compara; cada contribuição de regra de
    /// derivação vincula o valor que produz para o dado derivado.
    /// </summary>
    public static VinculosDeDados De(
        IEnumerable<string> dados,
        IEnumerable<(string Dado, JsonElement Valor)> condicoes,
        IEnumerable<(string Dado, string Valor)>? contribuicoes = null)
    {
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(condicoes);

        HashSet<string> vinculados = new(dados, StringComparer.Ordinal);
        HashSet<(string, string)> valores = [.. contribuicoes ?? []];
        foreach ((string dado, JsonElement valor) in condicoes)
        {
            vinculados.Add(dado);
            valores.UnionWith(ValoresTextuaisCitados(dado, valor));
        }

        return new VinculosDeDados(vinculados, valores);
    }

    private static IEnumerable<(string, string)> ValoresTextuaisCitados(string dado, JsonElement valor)
    {
        IEnumerable<JsonElement> citados = valor.ValueKind == JsonValueKind.Array ? valor.EnumerateArray() : [valor];

        return citados.Where(static v => v.ValueKind == JsonValueKind.String && TextoJson.TentarLer(v, out _))
            .Select(v => (dado, v.GetString()!));
    }
}
