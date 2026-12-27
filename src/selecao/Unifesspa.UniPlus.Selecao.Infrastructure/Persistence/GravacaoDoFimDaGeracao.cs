namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using System.Runtime.CompilerServices;

using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>Cada tentativa abre a própria transação e começa e termina com o contexto sem nenhuma entidade rastreada.</summary>
internal sealed partial class GravacaoDoFimDaGeracao(
    UniPlusDbContext contexto, TimeProvider relogio, ILogger<GravacaoDoFimDaGeracao> logger) : IGravacaoDoFimDaGeracao
{
    /// <summary>A espera depois de cada tentativa que encontrou a trava ocupada; a última se repete.</summary>
    internal static readonly TimeSpan[] Esperas =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10)];

    public async Task ExecutarAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operacao);
        for (int tentativa = 0; !await GravarAsync(operacao, cancellationToken).ConfigureAwait(false); tentativa++)
        {
            TimeSpan espera = Esperas[Math.Min(tentativa, Esperas.Length - 1)];
            LogTravaOcupada(logger, espera);
            await Task.Delay(espera, relogio, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <returns>Falso, sem gravar nada, quando a trava estava ocupada.</returns>
    private async Task<bool> GravarAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken)
    {
        contexto.ChangeTracker.Clear();
        try
        {
            await GravarNaTransacaoAsync(operacao, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (EsperaPelaTravaEsgotadaException)
        {
            return false;
        }
        finally
        {
            contexto.ChangeTracker.Clear();
        }
    }

    private async Task GravarNaTransacaoAsync(Func<CancellationToken, Task> operacao, CancellationToken cancellationToken)
    {
        IDbContextTransaction transacao = await contexto.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using ConfiguredAsyncDisposable descarte = transacao.ConfigureAwait(false);
        await operacao(cancellationToken).ConfigureAwait(false);
        await contexto.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transacao.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A trava está ocupada por outra operação; a gravação do fim da geração do documento do resultado será tentada de novo em {Espera}")]
    private static partial void LogTravaOcupada(ILogger logger, TimeSpan espera);
}
