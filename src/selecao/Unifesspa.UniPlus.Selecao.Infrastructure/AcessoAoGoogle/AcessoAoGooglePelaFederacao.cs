namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Faz os três passos do acesso sem chave guardada e mantém em memória o token de cada conjunto de escopos até pouco
/// antes de vencer.
/// </summary>
internal sealed class AcessoAoGooglePelaFederacao(
    TrocaDoTokenDoPod trocaDoTokenDoPod,
    AssinaturaPelaContaDeServico assinatura,
    TrocaDaAssinaturaPeloTokenDeAcesso trocaDaAssinatura,
    TimeProvider relogio) : IAcessoAoGoogle, IDisposable
{
    private static readonly TimeSpan MargemAntesDoVencimento = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, TokenGuardado> _guardados = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _trava = new(initialCount: 1, maxCount: 1);

    public async Task<Result<string>> ObterTokenDeAcessoAsync(
        IReadOnlyCollection<string> escopos, CancellationToken cancellationToken)
    {
        string pedidos = Juntar(escopos);

        await _trava.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return _guardados.TryGetValue(pedidos, out TokenGuardado? guardado) && AindaServe(guardado)
                ? Result<string>.Success(guardado.Valor)
                : await ObterNovoAsync(pedidos, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _trava.Release();
        }
    }

    public void Dispose() => _trava.Dispose();

    private static string Juntar(IReadOnlyCollection<string> escopos)
    {
        ArgumentNullException.ThrowIfNull(escopos);
        if (escopos.Count == 0)
        {
            throw new ArgumentException("Informe ao menos um escopo.", nameof(escopos));
        }

        return string.Join(' ', escopos.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    private bool AindaServe(TokenGuardado guardado) => relogio.GetUtcNow() < guardado.VenceEm - MargemAntesDoVencimento;

    private async Task<Result<string>> ObterNovoAsync(string escopos, CancellationToken cancellationToken)
    {
        Result<string> assinado = await ObterPedidoAssinadoAsync(escopos, cancellationToken).ConfigureAwait(false);
        if (assinado.IsFailure)
        {
            return assinado;
        }

        // Contada de antes da chamada, a validade nunca passa da que o Google concedeu.
        DateTimeOffset pedidoEm = relogio.GetUtcNow();
        Result<TokenEmitidoPeloGoogle> token = await trocaDaAssinatura
            .TrocarAsync(assinado.Value!, cancellationToken)
            .ConfigureAwait(false);

        return token.IsSuccess ? Guardar(escopos, token.Value!, pedidoEm) : Result<string>.Failure(token.Error!);
    }

    private async Task<Result<string>> ObterPedidoAssinadoAsync(string escopos, CancellationToken cancellationToken)
    {
        Result<string> federado = await trocaDoTokenDoPod.TrocarAsync(cancellationToken).ConfigureAwait(false);

        return federado.IsSuccess
            ? await assinatura.AssinarAsync(federado.Value!, escopos, cancellationToken).ConfigureAwait(false)
            : federado;
    }

    private Result<string> Guardar(string escopos, TokenEmitidoPeloGoogle token, DateTimeOffset pedidoEm)
    {
        _guardados[escopos] = new TokenGuardado(token.Valor, pedidoEm.AddSeconds(token.ValidadeEmSegundos));

        return Result<string>.Success(token.Valor);
    }

    private sealed record TokenGuardado(string Valor, DateTimeOffset VenceEm)
    {
        public override string ToString() => nameof(TokenGuardado);
    }
}
