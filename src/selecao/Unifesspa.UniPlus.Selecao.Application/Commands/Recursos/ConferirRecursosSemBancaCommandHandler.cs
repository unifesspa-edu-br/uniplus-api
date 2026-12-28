namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma página da conferência periódica: só pede de novo o encaminhamento de quem já tem para onde ir.</summary>
public static partial class ConferirRecursosSemBancaCommandHandler
{
    public static async Task<(PaginaDeRecursosConferida Resposta, IEnumerable<object> Mensagens)> Handle(
        ConferirRecursosSemBancaCommand command, IJulgamentosDeRecurso julgamentos,
        DistribuicaoDoRecursoDeChamada distribuicao, IOptions<EncaminhamentoAsBancasOptions> opcoes,
        ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(opcoes);
        if (!await julgamentos.TentarExclusividadeDosRecursosSemBancaAsync(cancellationToken).ConfigureAwait(false)) return (new(null), []);
        int limite = opcoes.Value.TamanhoDaPagina;
        IReadOnlyList<RecursoSemBanca> lidos = await julgamentos.ListarSemBancaAsync(command.DepoisDoJulgamentoId, limite, cancellationToken)
            .ConfigureAwait(false);
        IEnumerable<object> mensagens = await PedidosAsync(lidos, julgamentos, distribuicao, logger, cancellationToken).ConfigureAwait(false);
        return (new(lidos.Count < limite ? null : lidos[^1].JulgamentoId), mensagens);
    }

    private static async Task<List<object>> PedidosAsync(IReadOnlyList<RecursoSemBanca> lidos, IJulgamentosDeRecurso julgamentos,
        DistribuicaoDoRecursoDeChamada distribuicao, ILogger logger, CancellationToken cancellationToken)
    {
        List<object> pedidos = [];
        foreach (IGrouping<Guid, RecursoSemBanca> processo in lidos.GroupBy(static recurso => recurso.ProcessoSeletivoId))
        {
            // O processo que não se consegue apurar fica registrado e não impede a conferência dos outros.
            try
            {
                pedidos.AddRange(await PedidosDoProcessoAsync(processo, julgamentos, distribuicao, cancellationToken).ConfigureAwait(false));
            }
            catch (InvalidOperationException ex)
            {
                LogNaoApurado(logger, processo.Key, ex);
            }
        }

        return pedidos;
    }

    private static async Task<List<object>> PedidosDoProcessoAsync(IGrouping<Guid, RecursoSemBanca> processo,
        IJulgamentosDeRecurso julgamentos, DistribuicaoDoRecursoDeChamada distribuicao, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. processo.Select(static recurso => recurso.JulgamentoId)];
        IReadOnlyList<JulgamentoDeRecurso> lidos = await julgamentos.ListarParaEncaminharAsync(processo.Key, ids, cancellationToken).ConfigureAwait(false);
        Dictionary<JulgamentoDeRecurso, RecursoDeChamadaParaAUnidade> situacoes =
            await distribuicao.LerParaConsultaAsync(processo.Key, lidos, cancellationToken).ConfigureAwait(false);
        return [.. situacoes.Where(static par => par.Value.Decisao.Situacao == SituacaoDoEncaminhamentoDaChamada.Escolhida)
            .Select(par => (object)new EncaminharRecursoSemBanca(processo.Key, par.Key.Id))];
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Não foi possível conferir os recursos sem banca do processo {ProcessoSeletivoId}.")]
    private static partial void LogNaoApurado(ILogger logger, Guid processoSeletivoId, Exception exception);
}
