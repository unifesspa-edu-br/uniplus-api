namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Buffers;
using System.Text.Json.Serialization;

// Classe, e não record: o texto gerado para o record incluiria o token.
internal sealed class TokenEmitidoPeloGoogle : IRespostaDoGoogle
{
    private static readonly SearchValues<char> AlfabetoBearer =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-._~+/");

    [JsonPropertyName("access_token")]
    public string Valor { get; init; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ValidadeEmSegundos { get; init; }

    [JsonIgnore]
    public bool EstaCompleta => ValidadeEmSegundos > 0 && TemFormatoDeBearer();

    // RFC 6750, seção 2.1: ao menos um caractere do alfabeto, com '=' apenas no fim.
    private bool TemFormatoDeBearer()
    {
        ReadOnlySpan<char> semPreenchimento = Valor.AsSpan().TrimEnd('=');

        return !semPreenchimento.IsEmpty && !semPreenchimento.ContainsAnyExcept(AlfabetoBearer);
    }
}
