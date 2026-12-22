namespace Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

using System.Net;
using System.Net.Http.Headers;

/// <summary>
/// Põe em cada requisição o token do serviço consultado e, se ele responder 401, renova o token e reenvia a mesma
/// requisição uma única vez. A segunda recusa é devolvida a quem chamou.
/// </summary>
internal sealed class AutenticacaoDeServicoHandler : DelegatingHandler
{
    private const string EsquemaBearer = "Bearer";

    private readonly ProvedorDeTokenDeServico _tokens;

    public AutenticacaoDeServicoHandler(ProvedorDeTokenDeServico tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        _tokens = tokens;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await GuardarCorpoEmMemoriaAsync(request.Content, cancellationToken).ConfigureAwait(false);

        string token = await _tokens.ObterAsync(cancellationToken).ConfigureAwait(false);
        HttpResponseMessage resposta = await EnviarAsync(request, token, cancellationToken).ConfigureAwait(false);
        if (resposta.StatusCode is not HttpStatusCode.Unauthorized)
        {
            return resposta;
        }

        resposta.Dispose();
        await _tokens.DescartarAsync(token, cancellationToken).ConfigureAwait(false);
        string renovado = await _tokens.ObterAsync(cancellationToken).ConfigureAwait(false);
        return await EnviarAsync(request, renovado, cancellationToken).ConfigureAwait(false);
    }

    // O primeiro envio pode consumir o corpo, e sem a cópia em memória o segundo não teria o que mandar.
    private static async Task GuardarCorpoEmMemoriaAsync(HttpContent? corpo, CancellationToken cancellationToken)
    {
        if (corpo is not null)
        {
            await corpo.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage request, string token, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue(EsquemaBearer, token);
        return base.SendAsync(request, cancellationToken);
    }
}
