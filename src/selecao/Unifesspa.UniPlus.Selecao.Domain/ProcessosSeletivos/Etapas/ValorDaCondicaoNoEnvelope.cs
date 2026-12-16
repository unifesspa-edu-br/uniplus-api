namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using System.Text.Json;

/// <summary>Os valores que a forma congelada das condições consegue reidratar.</summary>
public static class ValorDaCondicaoNoEnvelope
{
    public static bool Representavel(JsonElement valor) => valor.ValueKind switch
    {
        JsonValueKind.Number => valor.TryGetInt64(out _),
        JsonValueKind.String or JsonValueKind.True or JsonValueKind.False => true,
        JsonValueKind.Array => valor.EnumerateArray().All(static elemento => elemento.ValueKind == JsonValueKind.String),
        _ => false,
    };
}
