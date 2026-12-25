namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Net.Http.Headers;

/// <summary>
/// Põe a credencial no cabeçalho só no último passo do envio e a retira em seguida. Fora daqui a requisição a leva apenas
/// nas opções, que não saem no texto dela nem nos registros do cliente HTTP.
/// </summary>
internal sealed class AutorizacaoNoEnvio(HttpMessageHandler interno) : DelegatingHandler(interno)
{
    public static readonly HttpRequestOptionsKey<string> TokenDoPortador = new("uniplus.google.token_do_portador");

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(TokenDoPortador, out string? token))
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        try
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            request.Headers.Authorization = null;
        }
    }
}
