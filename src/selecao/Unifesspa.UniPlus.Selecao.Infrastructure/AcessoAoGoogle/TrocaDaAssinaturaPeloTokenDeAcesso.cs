namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Terceiro passo: troca o pedido assinado pelo token de acesso que as APIs do Google aceitam.</summary>
internal sealed class TrocaDaAssinaturaPeloTokenDeAcesso(ChamadaAoGoogle chamada)
{
    public static readonly Uri Endereco = new("https://oauth2.googleapis.com/token");

    public async Task<Result<TokenEmitidoPeloGoogle>> TrocarAsync(string pedidoAssinado, CancellationToken cancellationToken)
    {
        using HttpRequestMessage requisicao = new(HttpMethod.Post, Endereco)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = pedidoAssinado,
            }),
        };

        return await chamada
            .EnviarAsync<TokenEmitidoPeloGoogle>(
                PassoDoAcessoAoGoogle.TrocaDaAssinaturaPeloTokenDeAcesso, requisicao, cancellationToken)
            .ConfigureAwait(false);
    }
}
