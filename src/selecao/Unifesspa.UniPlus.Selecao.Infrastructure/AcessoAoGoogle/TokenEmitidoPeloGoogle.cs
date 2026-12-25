namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Text.Json.Serialization;

// Classe, e não record: o texto gerado para o record incluiria o token.
internal sealed class TokenEmitidoPeloGoogle : IRespostaDoGoogle
{
    [JsonPropertyName("access_token")]
    public string Valor { get; init; } = string.Empty;

    [JsonPropertyName("expires_in")]
    public int ValidadeEmSegundos { get; init; }

    [JsonIgnore]
    public bool EstaCompleta => !string.IsNullOrWhiteSpace(Valor) && ValidadeEmSegundos > 0;
}
