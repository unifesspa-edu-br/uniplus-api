namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;

using Microsoft.Extensions.Logging;

using Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

/// <summary>
/// Encaminha uma convocação às bancas. O registro de execução leva só o processo, a convocação e quantidades.
/// </summary>
public sealed partial class EncaminharConvocacaoAsBancasHandler(IAgendaDasBancasRepository agenda, TimeProvider relogio)
{
    public async Task<IEnumerable<object>> Handle(EncaminharConvocacaoAsBancas pedido, IProcessoSeletivoRepository processos, IConvocacaoReader convocacoes,
        EncaminhamentoDaConvocacaoAsBancas encaminhamento, IUnitOfWork unitOfWork, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(convocacoes);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(logger);
        await processos.TravarParaLeituraAsync(pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (await LerAsync(pedido, convocacoes, logger, cancellationToken).ConfigureAwait(false) is not { } convocacao) return [];

        ResultadoDoEncaminhamento resultado = await encaminhamento.EncaminharAsync(convocacao, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        Registrar(logger, pedido, resultado);
        return [.. resultado.Mensagens, .. await PedirConvitesAsync(pedido, cancellationToken).ConfigureAwait(false)];
    }

    private async Task<IEnumerable<object>> PedirConvitesAsync(EncaminharConvocacaoAsBancas pedido, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> bancas = await agenda.ListarBancasDaConvocacaoEmSessoesFuturasAsync(
            pedido.ProcessoSeletivoId, pedido.ConvocacaoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return bancas.Count == 0 ? [] : [new RefazerConvitesDasBancas(pedido.ProcessoSeletivoId, bancas)];
    }

    private static async Task<ConvocacaoView?> LerAsync(
        EncaminharConvocacaoAsBancas pedido, IConvocacaoReader convocacoes, ILogger logger, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(pedido.InscricaoId, cancellationToken).ConfigureAwait(false);
        ConvocacaoView? convocacao = daInscricao.SingleOrDefault(lida => lida.Id == pedido.ConvocacaoId);
        if (convocacao is null) LogConvocacaoNaoEncontrada(logger, pedido.ProcessoSeletivoId, pedido.ConvocacaoId);
        return convocacao is null || convocacao.ProcessoSeletivoId == pedido.ProcessoSeletivoId
            ? convocacao
            : throw new InvalidOperationException($"A convocação {pedido.ConvocacaoId} não é do processo {pedido.ProcessoSeletivoId}.");
    }

    private static void Registrar(ILogger logger, EncaminharConvocacaoAsBancas pedido, ResultadoDoEncaminhamento resultado)
    {
        LogEncaminhada(logger, pedido.ProcessoSeletivoId, pedido.ConvocacaoId, resultado.Encaminhadas, resultado.SemBancaPronta);
        if (resultado.SemBancaPrevista > 0)
            LogSemBancaPrevista(logger, pedido.ProcessoSeletivoId, pedido.ConvocacaoId, resultado.SemBancaPrevista);
        if (resultado.EtapasIndeterminadas > 0)
            LogEtapaIndeterminada(logger, pedido.ProcessoSeletivoId, pedido.ConvocacaoId, resultado.EtapasIndeterminadas);
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Convocação {ConvocacaoId} do processo {ProcessoSeletivoId}: {Encaminhadas} encaminhamentos feitos e {SemBancaPronta} análises à espera.")]
    private static partial void LogEncaminhada(ILogger logger, Guid processoSeletivoId, Guid convocacaoId, int encaminhadas, int semBancaPronta);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "A convocação {ConvocacaoId} do processo {ProcessoSeletivoId} não foi encontrada entre as publicadas; nada foi encaminhado.")]
    private static partial void LogConvocacaoNaoEncontrada(ILogger logger, Guid processoSeletivoId, Guid convocacaoId);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Convocação {ConvocacaoId} do processo {ProcessoSeletivoId}: {Analises} análises sem banca prevista no edital para a modalidade.")]
    private static partial void LogSemBancaPrevista(ILogger logger, Guid processoSeletivoId, Guid convocacaoId, int analises);

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Convocação {ConvocacaoId} do processo {ProcessoSeletivoId}: os dados da inscrição não permitem saber se a pessoa passa por {Etapas} etapas.")]
    private static partial void LogEtapaIndeterminada(ILogger logger, Guid processoSeletivoId, Guid convocacaoId, int etapas);
}
