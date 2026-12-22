namespace Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

using VaultSharp;

/// <summary>
/// Cliente do Vault com um único login, feito no primeiro uso e aguardado por todas as operações.
/// </summary>
/// <remarks>
/// O <see cref="VaultClient"/> guarda o resultado do login, inclusive a falha: depois de um login recusado,
/// o mesmo cliente nunca mais funciona. <see cref="LoginFalhou"/> diz quando ele precisa ser trocado.
/// </remarks>
internal sealed class ClienteDoVault(VaultClient cliente, Func<Task> entrar)
{
    private readonly Lazy<Task> _login = new(
        async () => await entrar().ConfigureAwait(false),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>O login terminou sem sucesso: por erro ou por cancelamento, que é como termina o tempo esgotado.</summary>
    public bool LoginFalhou => _login is { IsValueCreated: true, Value: { IsCompleted: true, IsCompletedSuccessfully: false } };

    /// <summary>
    /// Aguarda o login e executa <paramref name="operacao"/>. A falha do login sobe sem alteração, e a
    /// operação não é tentada.
    /// </summary>
    public async Task<T> ExecutarAsync<T>(Func<VaultClient, Task<T>> operacao)
    {
        await _login.Value.ConfigureAwait(false);
        return await operacao(cliente).ConfigureAwait(false);
    }
}
