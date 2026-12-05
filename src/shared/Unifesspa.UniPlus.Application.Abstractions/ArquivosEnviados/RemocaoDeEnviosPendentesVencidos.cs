namespace Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.ArquivosEnviados;

public sealed partial class RemocaoDeEnviosPendentesVencidos(TimeProvider clock, ILogger<RemocaoDeEnviosPendentesVencidos> logger)
{
    public const int TamanhoDoLote = 100;

    // A URL pode ser assinada depois de gravado o prazo e um envio aceito no fim pode terminar depois.
    public static readonly TimeSpan Tolerancia = TimeSpan.FromHours(1);

    public async Task<int> RemoverAsync(IReadOnlyList<FonteDeEnviosPendentes> fontes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fontes);
        DateTimeOffset corte = clock.GetUtcNow() - Tolerancia;
        int removidos = 0;
        foreach (FonteDeEnviosPendentes fonte in fontes)
        {
            removidos += await RemoverVencidosAsync(fonte, corte, cancellationToken).ConfigureAwait(false);
        }

        if (removidos > 0)
        {
            LogRemovidos(logger, removidos);
        }

        return removidos;
    }

    private async Task<int> RemoverVencidosAsync(FonteDeEnviosPendentes fonte, DateTimeOffset corte, CancellationToken cancellationToken)
    {
        int removidos = 0;
        while (true)
        {
            IReadOnlyList<ArquivoPendenteVencido> lote = await fonte.Repositorio
                .ListarPendentesVencidosAsync(corte, TamanhoDoLote, cancellationToken)
                .ConfigureAwait(false);
            DesfechoDoLote desfecho = await RemoverLoteAsync(fonte, lote, corte, cancellationToken).ConfigureAwait(false);
            removidos += desfecho.Removidos;

            if (desfecho.HouveFalha || lote.Count < TamanhoDoLote)
            {
                return removidos;
            }
        }
    }

    private async Task<DesfechoDoLote> RemoverLoteAsync(
        FonteDeEnviosPendentes fonte, IReadOnlyList<ArquivoPendenteVencido> lote, DateTimeOffset corte, CancellationToken cancellationToken)
    {
        int removidos = 0;
        bool houveFalha = false;
        foreach (ArquivoPendenteVencido pendente in lote)
        {
            DesfechoDaRemocao desfecho = await RemoverPendenteAsync(fonte, pendente, corte, cancellationToken).ConfigureAwait(false);
            removidos += desfecho == DesfechoDaRemocao.Removido ? 1 : 0;
            houveFalha |= desfecho == DesfechoDaRemocao.Falhou;
        }

        return new DesfechoDoLote(removidos, houveFalha);
    }

    private async Task<DesfechoDaRemocao> RemoverPendenteAsync(
        FonteDeEnviosPendentes fonte, ArquivoPendenteVencido pendente, DateTimeOffset corte, CancellationToken cancellationToken)
    {
        try
        {
            bool removido = await fonte.Repositorio
                .RemoverSePendenteVencidoAsync(
                    pendente.Id, corte, ct => RemoverObjetosAsync(pendente.ChavesDeObjeto, fonte.RemoverObjeto, ct), cancellationToken)
                .ConfigureAwait(false);
            return removido ? DesfechoDaRemocao.Removido : DesfechoDaRemocao.Preservado;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFalhaAoRemoverPendente(logger, pendente.Id, ex);
            return DesfechoDaRemocao.Falhou;
        }
    }

    private static async Task RemoverObjetosAsync(
        IReadOnlyList<string> chaves, Func<string, CancellationToken, Task> removerObjeto, CancellationToken cancellationToken)
    {
        foreach (string chave in chaves)
        {
            await removerObjeto(chave, cancellationToken).ConfigureAwait(false);
        }
    }

    private sealed record DesfechoDoLote(int Removidos, bool HouveFalha);

    private enum DesfechoDaRemocao
    {
        Removido,
        Preservado,
        Falhou,
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Removidos {Quantidade} envios de arquivo pendentes vencidos")]
    private static partial void LogRemovidos(ILogger logger, int quantidade);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Falha ao remover o envio pendente vencido {RegistroId} e os objetos dele; o registro fica para a próxima execução")]
    private static partial void LogFalhaAoRemoverPendente(ILogger logger, Guid registroId, Exception exception);
}
