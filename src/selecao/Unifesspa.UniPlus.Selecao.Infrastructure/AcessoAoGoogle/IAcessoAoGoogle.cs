namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O acesso do Uni+ às APIs do Google, em nome da conta organizadora das salas e sem chave guardada.</summary>
internal interface IAcessoAoGoogle
{
    /// <summary>Devolve um token de acesso com os escopos pedidos.</summary>
    /// <returns>
    /// Falha com um código de <see cref="AcessoAoGoogleErrorCodes"/> quando a integração está desligada ou o Google não
    /// entrega o token. O erro não carrega token, resposta do Google, endereço nem nome de conta.
    /// </returns>
    Task<Result<string>> ObterTokenDeAcessoAsync(IReadOnlyCollection<string> escopos, CancellationToken cancellationToken);
}
