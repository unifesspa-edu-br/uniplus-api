namespace Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;

using Cryptography;

/// <summary>
/// Consulta todas as chaves do Vault em paralelo e reaproveita o resultado por um intervalo, saudável ou não, para que
/// cada consulta de saúde, que é pública, não vire chamadas ao Vault.
/// </summary>
/// <param name="chaves">As chaves verificadas.</param>
/// <param name="consultar">Usa uma chave e devolve o motivo da falha, ou nulo quando ela respondeu.</param>
/// <param name="relogio">Relógio do prazo de cada chave e do intervalo de reaproveitamento.</param>
internal sealed class VerificacaoDasChavesDoVault(
    IReadOnlyList<ChaveDoVault> chaves, Func<ChaveDoVault, Task<string?>> consultar, TimeProvider relogio)
{
    internal static readonly TimeSpan PrazoPorChave = TimeSpan.FromSeconds(2);
    internal static readonly TimeSpan IntervaloDeReaproveitamento = TimeSpan.FromSeconds(60);

    private readonly Lock _trava = new();
    private Task<(IReadOnlyDictionary<ChaveDoVault, string> Falhas, DateTimeOffset ConcluidaEm)>? _execucao;

    public IReadOnlyList<ChaveDoVault> Chaves => chaves;

    /// <summary>
    /// As chaves que falharam e o motivo de cada uma; vazio quando todas responderam. Quem pede enquanto uma execução está
    /// em curso espera por ela, e cancelar o pedido encerra só a própria espera.
    /// </summary>
    public async Task<IReadOnlyDictionary<ChaveDoVault, string>> ObterFalhasAsync(CancellationToken cancellationToken)
    {
        (IReadOnlyDictionary<ChaveDoVault, string> falhas, _) =
            await ExecucaoEmUso().WaitAsync(cancellationToken).ConfigureAwait(false);
        return falhas;
    }

    private Task<(IReadOnlyDictionary<ChaveDoVault, string> Falhas, DateTimeOffset ConcluidaEm)> ExecucaoEmUso()
    {
        lock (_trava)
        {
            if (_execucao is null || PrecisaRepetir(_execucao))
            {
                _execucao = ExecutarAsync();
            }

            return _execucao;
        }
    }

    private bool PrecisaRepetir(Task<(IReadOnlyDictionary<ChaveDoVault, string> Falhas, DateTimeOffset ConcluidaEm)> execucao) =>
        execucao.IsCompleted
        && (!execucao.IsCompletedSuccessfully
            || relogio.GetUtcNow() >= execucao.Result.ConcluidaEm + IntervaloDeReaproveitamento);

    private async Task<(IReadOnlyDictionary<ChaveDoVault, string> Falhas, DateTimeOffset ConcluidaEm)> ExecutarAsync()
    {
        (ChaveDoVault Chave, string? Motivo)[] respostas =
            await Task.WhenAll(chaves.Select(ConsultarNoPrazoAsync)).ConfigureAwait(false);

        Dictionary<ChaveDoVault, string> falhas = respostas
            .Where(static resposta => resposta.Motivo is not null)
            .ToDictionary(static resposta => resposta.Chave, static resposta => resposta.Motivo!);
        return (falhas, relogio.GetUtcNow());
    }

    /// <summary>O cliente do Vault não aceita cancelamento: vencido o prazo, a chamada pendente é deixada para trás.</summary>
    private async Task<(ChaveDoVault Chave, string? Motivo)> ConsultarNoPrazoAsync(ChaveDoVault chave)
    {
        try
        {
            return (chave, await consultar(chave).WaitAsync(PrazoPorChave, relogio).ConfigureAwait(false));
        }
        catch (TimeoutException)
        {
            return (chave, ConsultaDasChavesNoVault.SemRespostaNoPrazo);
        }
    }
}
