namespace Unifesspa.UniPlus.Selecao.Domain.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Formularios;

public static class PreferenciaDoNome
{
    public static IReadOnlyList<string> CodigosDosNomes { get; } = Array.AsReadOnly<string>(
        [ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.NomeSocial]);

    public static IReadOnlyList<string> DadosDoNome { get; } = Array.AsReadOnly<string>(
        [CodigosDosNomes[0], ConjuntoBasicoDaInscricao.DesejaNomeSocial, CodigosDosNomes[1]]);

    public static string? NomeCivil(IReadOnlyDictionary<string, JsonElement> respostas) => Texto(respostas, ConjuntoBasicoDaInscricao.Nome);

    public static string? NomeSocial(IReadOnlyDictionary<string, JsonElement> respostas) => Texto(respostas, ConjuntoBasicoDaInscricao.NomeSocial);

    public static string? NomeDeExibicao(IReadOnlyDictionary<string, JsonElement> respostas) =>
        NomeDeExibicao(NomeCivil(respostas), NomeSocial(respostas), DesejaNomeSocial(respostas));

    private static string? Texto(IReadOnlyDictionary<string, JsonElement> respostas, string codigo)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        return respostas.TryGetValue(codigo, out JsonElement valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
    }

    public static bool DesejaNomeSocial(IReadOnlyDictionary<string, JsonElement> respostas)
    {
        ArgumentNullException.ThrowIfNull(respostas);
        return respostas.TryGetValue(ConjuntoBasicoDaInscricao.DesejaNomeSocial, out JsonElement valor)
            && valor.ValueKind == JsonValueKind.True;
    }

    private static string? NomeDeExibicao(string? nomeCivil, string? nomeSocial, bool desejaNomeSocial)
    {
        if (desejaNomeSocial && !string.IsNullOrWhiteSpace(nomeSocial))
        {
            return nomeSocial.Trim();
        }

        return string.IsNullOrWhiteSpace(nomeCivil) ? null : nomeCivil.Trim();
    }
}
