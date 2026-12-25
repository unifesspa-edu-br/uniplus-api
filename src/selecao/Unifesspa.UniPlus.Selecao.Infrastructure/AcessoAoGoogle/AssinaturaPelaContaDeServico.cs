namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Segundo passo: pede à API IAM Credentials que a conta de serviço assine o pedido de acesso em nome da conta
/// organizadora (delegação em todo o domínio). A chave que assina fica no Google.
/// </summary>
internal sealed class AssinaturaPelaContaDeServico(
    ConfiguracaoDoAcessoAoGoogle configuracao, ChamadaAoGoogle chamada, TimeProvider relogio)
{
    // O máximo que o Google aceita para o pedido assinado.
    private static readonly TimeSpan ValidadeDoPedido = TimeSpan.FromHours(1);

    public async Task<Result<string>> AssinarAsync(string tokenFederado, string escopos, CancellationToken cancellationToken)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, Endereco())
        {
            Content = JsonContent.Create(new { payload = JsonSerializer.Serialize(Declaracoes(escopos)) }),
        };
        requisicao.Options.Set(AutorizacaoNoEnvio.TokenDoPortador, tokenFederado);

        Result<PedidoAssinado> assinado = await chamada
            .EnviarAsync<PedidoAssinado>(PassoDoAcessoAoGoogle.AssinaturaPelaContaDeServico, requisicao, cancellationToken)
            .ConfigureAwait(false);

        return assinado.IsSuccess ? Result<string>.Success(assinado.Value!.Jwt) : Result<string>.Failure(assinado.Error!);
    }

    private Uri Endereco() => new(
        "https://iamcredentials.googleapis.com/v1/projects/-/serviceAccounts/"
        + $"{Uri.EscapeDataString(configuracao.Opcoes.ServiceAccountEmail)}:signJwt");

    private DeclaracoesDoPedido Declaracoes(string escopos)
    {
        DateTimeOffset agora = relogio.GetUtcNow();

        return new DeclaracoesDoPedido(
            configuracao.Opcoes.ServiceAccountEmail,
            configuracao.Opcoes.OrganizerEmail,
            escopos,
            TrocaDaAssinaturaPeloTokenDeAcesso.Endereco.AbsoluteUri,
            agora.ToUnixTimeSeconds(),
            agora.Add(ValidadeDoPedido).ToUnixTimeSeconds());
    }

    private sealed record DeclaracoesDoPedido(
        [property: JsonPropertyName("iss")] string Emissor,
        [property: JsonPropertyName("sub")] string EmNomeDe,
        [property: JsonPropertyName("scope")] string Escopos,
        [property: JsonPropertyName("aud")] string Destinatario,
        [property: JsonPropertyName("iat")] long EmitidoEm,
        [property: JsonPropertyName("exp")] long VenceEm);

    // Classe, e não record: o texto gerado para o record incluiria o pedido assinado.
    private sealed class PedidoAssinado : IRespostaDoGoogle
    {
        [JsonPropertyName("signedJwt")]
        public string Jwt { get; init; } = string.Empty;

        [JsonIgnore]
        public bool EstaCompleta => !string.IsNullOrWhiteSpace(Jwt);
    }
}
