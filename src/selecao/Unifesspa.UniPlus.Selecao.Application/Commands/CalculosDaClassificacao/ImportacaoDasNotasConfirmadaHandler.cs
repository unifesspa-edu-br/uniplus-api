namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Inicia o cálculo da classificação depois da confirmação do fim da importação das notas. A recusa de negócio só é registrada, sem
/// nova tentativa: quem resolve a causa pede o cálculo.
/// </summary>
public static partial class ImportacaoDasNotasConfirmadaHandler
{
    public static async Task Handle(ImportacaoDasNotasConfirmada mensagem, IProcessoSeletivoRepository processos,
        CalculoDaClassificacaoAposAConfirmacao calculo, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(logger);
        await processos.TravarParaCalcularAClassificacaoAsync(mensagem.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<DesfechoDoCalculoAposAConfirmacao> desfecho = await calculo.CalcularAsync(mensagem, cancellationToken).ConfigureAwait(false);
        // A inscrição que muda durante o cálculo deixa gravação pela metade: só a exceção desfaz a transação e repete a mensagem.
        if (desfecho.Error?.Code == ConcorrenciaErrorCodes.Conflito)
            throw new InvalidOperationException(desfecho.Error.Message);
        Registrar(logger, mensagem, desfecho);
    }

    private static void Registrar(ILogger logger, ImportacaoDasNotasConfirmada mensagem, Result<DesfechoDoCalculoAposAConfirmacao> desfecho)
    {
        if (desfecho.IsSuccess)
        {
            LogConcluido(logger, mensagem.ProcessoSeletivoId, mensagem.ConfirmacaoId, desfecho.Value);
            return;
        }

        string codigos = string.Join(", ", desfecho.Errors.Select(static erro => erro.Error.Code).Distinct(StringComparer.Ordinal));
        LogRecusado(logger, mensagem.ProcessoSeletivoId, mensagem.ConfirmacaoId, codigos);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Cálculo após a confirmação {ConfirmacaoId} no processo {ProcessoSeletivoId}: {Desfecho}.")]
    private static partial void LogConcluido(ILogger logger, Guid processoSeletivoId, Guid confirmacaoId, DesfechoDoCalculoAposAConfirmacao desfecho);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Classificação não calculada após a confirmação {ConfirmacaoId} no processo {ProcessoSeletivoId}: {Codigos}.")]
    private static partial void LogRecusado(ILogger logger, Guid processoSeletivoId, Guid confirmacaoId, string codigos);
}
