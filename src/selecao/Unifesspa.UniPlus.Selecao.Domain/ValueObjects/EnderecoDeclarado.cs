namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>
/// A resposta de um campo de endereço, na forma que o componente de endereço do formulário envia:
/// componentes de texto e a cidade escolhida pelo código IBGE.
/// </summary>
/// <param name="Procedencia">Como o endereço foi preenchido no formulário: pela busca do CEP no Geo ou à mão.</param>
/// <param name="CepConfirmado">
/// O candidato confirmou, de forma explícita, que o CEP é o geral da cidade ou do bairro: o Geo só o
/// resolveu por faixa, e o número pode ser erro de digitação.
/// </param>
public sealed record EnderecoDeclarado(
    string? Cep,
    string? Logradouro,
    string? Numero,
    string? Complemento,
    string? Bairro,
    string? Distrito,
    string? CidadeCodigoIbge,
    string? CidadeNome,
    string? CidadeUf,
    string? Latitude,
    string? Longitude,
    string? NivelResolucao,
    string? Procedencia,
    bool? CepConfirmado = null)
{
    /// <summary>
    /// O complemento é onde o candidato descreve o endereço real quando o CEP é o geral da cidade:
    /// cabe uma descrição, não um texto sem fim.
    /// </summary>
    public const int ComplementoMaxLength = 300;

    private const int CepDigitos = 8;

    /// <summary>O nome do componente de logradouro no JSON do endereço.</summary>
    public const string ComponenteLogradouro = "logradouro";

    /// <summary>O nome do componente de bairro no JSON do endereço.</summary>
    public const string ComponenteBairro = "bairro";

    private static readonly string[] Componentes =
        ["cep", ComponenteLogradouro, "numero", "complemento", ComponenteBairro, "distrito", "latitude", "longitude", "nivelResolucao", "origem"];

    /// <summary>O nome do componente de confirmação do CEP no JSON do endereço.</summary>
    public const string ComponenteCepConfirmado = "cepConfirmado";

    private static readonly string[] ComponentesDaCidade = ["codigoIbge", "nome", "uf"];

    /// <summary>O CEP só com os 8 dígitos, aceitando o hífen e os pontos da máscara; nulo quando não for um CEP.</summary>
    public string? CepSomenteDigitos
    {
        get
        {
            if (Cep is null)
            {
                return null;
            }

            string digitos = new([.. Cep.Where(static c => c is not ('-' or '.' or ' '))]);
            return digitos.Length == CepDigitos && digitos.All(char.IsAsciiDigit) ? digitos : null;
        }
    }

    /// <summary>Nenhum componente foi preenchido: o endereço é uma resposta em branco, não um endereço sem CEP.</summary>
    public bool EmBranco =>
        new[] { Cep, Logradouro, Numero, Complemento, Bairro, Distrito, CidadeCodigoIbge, CidadeNome, CidadeUf }
            .All(string.IsNullOrWhiteSpace);

    /// <summary>Recusa o que não for objeto com esses componentes, todos texto ou nulos.</summary>
    public static bool TentarLer(JsonElement valor, out EnderecoDeclarado endereco)
    {
        endereco = null!;
        if (!ComponentesValidos(valor, Componentes, permiteCidade: true))
        {
            return false;
        }

        JsonElement? cidade = valor.TryGetProperty("cidade", out JsonElement c) && c.ValueKind != JsonValueKind.Null ? c : null;
        if (cidade is { } objetoCidade && !ComponentesValidos(objetoCidade, ComponentesDaCidade, permiteCidade: false))
        {
            return false;
        }

        endereco = CriarDoJson(valor, cidade);
        return true;
    }

    private static EnderecoDeclarado CriarDoJson(JsonElement valor, JsonElement? cidade) => new(
        Texto(valor, "cep"), Texto(valor, ComponenteLogradouro), Texto(valor, "numero"), Texto(valor, "complemento"),
        Texto(valor, ComponenteBairro), Texto(valor, "distrito"),
        cidade is { } ci ? Texto(ci, "codigoIbge") : null,
        cidade is { } cn ? Texto(cn, "nome") : null,
        cidade is { } cu ? Texto(cu, "uf") : null,
        Texto(valor, "latitude"), Texto(valor, "longitude"), Texto(valor, "nivelResolucao"), Texto(valor, "origem"),
        Confirmacao(valor));

    private static bool? Confirmacao(JsonElement valor) =>
        valor.TryGetProperty(ComponenteCepConfirmado, out JsonElement confirmado) && confirmado.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? confirmado.GetBoolean() : null;

    public JsonElement ParaJson() => JsonSerializer.SerializeToElement(ObjetoJson());

    private JsonObject ObjetoJson() => new()
    {
        ["cep"] = Cep,
        [ComponenteLogradouro] = Logradouro,
        ["numero"] = Numero,
        ["complemento"] = Complemento,
        [ComponenteBairro] = Bairro,
        ["distrito"] = Distrito,
        ["cidade"] = CidadeJson(),
        ["latitude"] = Latitude,
        ["longitude"] = Longitude,
        ["nivelResolucao"] = NivelResolucao,
        ["origem"] = Procedencia,
        [ComponenteCepConfirmado] = CepConfirmado,
    };

    private JsonObject? CidadeJson() =>
        CidadeCodigoIbge is null && CidadeNome is null && CidadeUf is null
            ? null
            : new JsonObject { ["codigoIbge"] = CidadeCodigoIbge, ["nome"] = CidadeNome, ["uf"] = CidadeUf };

    private static bool ComponentesValidos(JsonElement objeto, string[] componentes, bool permiteCidade) =>
        objeto.ValueKind == JsonValueKind.Object
        && objeto.EnumerateObject().All(p => ComponenteValido(p, componentes, permiteCidade));

    private static bool ComponenteValido(JsonProperty propriedade, string[] componentes, bool permiteCidade) =>
        (permiteCidade && propriedade.NameEquals("cidade"))
        || (permiteCidade && propriedade.NameEquals(ComponenteCepConfirmado) && propriedade.Value.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null)
        || (componentes.Contains(propriedade.Name, StringComparer.Ordinal) && propriedade.Value.ValueKind is JsonValueKind.String or JsonValueKind.Null);

    private static string? Texto(JsonElement objeto, string componente) =>
        objeto.TryGetProperty(componente, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
