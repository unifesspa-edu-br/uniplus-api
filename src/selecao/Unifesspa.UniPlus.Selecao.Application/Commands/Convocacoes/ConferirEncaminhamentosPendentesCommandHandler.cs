namespace Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;

using Domain.Interfaces;
using Domain.ValueObjects;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Services.EncaminhamentoAsBancas;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>
/// Alcança quem enviou antes de haver banca pronta e quem teve o pedido interrompido por uma falha. A posição avança por convocação
/// lida, e não por encaminhada: quem ainda espera banca não impede a conferência dos seguintes.
/// </summary>
public static partial class ConferirEncaminhamentosPendentesCommandHandler
{
    public static async Task<(PaginaDeEnviosConferida Resposta, IEnumerable<object> Mensagens)> Handle(
        ConferirEncaminhamentosPendentesCommand command, IEncaminhamentosDaConvocacaoRepository encaminhamentos, IConvocacaoReader convocacoes,
        EncaminhamentoDaConvocacaoAsBancas encaminhamento, IOptions<EncaminhamentoAsBancasOptions> opcoes, ILogger logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(encaminhamentos);
        ArgumentNullException.ThrowIfNull(convocacoes);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(logger);
        if (!await encaminhamentos.TentarExclusividadeDaConferenciaAsync(cancellationToken).ConfigureAwait(false)) return (new(null), []);

        int limite = opcoes.Value.TamanhoDaPagina;
        IReadOnlyList<EnvioAConferir> envios = await encaminhamentos
            .ListarEnviosAConferirAsync(command.DepoisDaConvocacaoId, limite, cancellationToken).ConfigureAwait(false);
        return (new(envios.Count < limite ? null : envios[^1].ConvocacaoId),
            await PedidosAsync(envios, convocacoes, encaminhamento, logger, cancellationToken).ConfigureAwait(false));
    }

    private static async Task<List<object>> PedidosAsync(IReadOnlyList<EnvioAConferir> envios, IConvocacaoReader convocacoes,
        EncaminhamentoDaConvocacaoAsBancas encaminhamento, ILogger logger, CancellationToken cancellationToken)
    {
        List<object> pedidos = [];
        HashSet<(Guid, Guid)> entrevistas = [];
        foreach (EnvioAConferir envio in envios)
        {
            if (await TemParaOndeIrAsync(envio, convocacoes, encaminhamento, entrevistas, logger, cancellationToken).ConfigureAwait(false))
                pedidos.Add(new EncaminharConvocacaoAsBancas(envio.ProcessoSeletivoId, envio.InscricaoId, envio.ConvocacaoId));
        }
        return pedidos;
    }

    // A convocação que não se consegue apurar fica registrada e não impede a conferência das outras.
    private static async Task<bool> TemParaOndeIrAsync(EnvioAConferir envio, IConvocacaoReader convocacoes,
        EncaminhamentoDaConvocacaoAsBancas encaminhamento, HashSet<(Guid, Guid)> entrevistas, ILogger logger, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConvocacaoView> daInscricao = await convocacoes.DaInscricaoAsync(envio.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (daInscricao.SingleOrDefault(lida => lida.Id == envio.ConvocacaoId) is not { } convocacao) return false;
        try
        {
            return await encaminhamento.TemParaOndeIrAsync(convocacao, entrevistas, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            LogNaoApurada(logger, envio.ProcessoSeletivoId, envio.ConvocacaoId, ex);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Error,
        Message = "Não foi possível conferir se a convocação {ConvocacaoId} do processo {ProcessoSeletivoId} espera banca.")]
    private static partial void LogNaoApurada(ILogger logger, Guid processoSeletivoId, Guid convocacaoId, Exception exception);
}
