namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Events;

/// <summary>
/// O julgamento só é aberto pela mensagem do recurso recebido. Fica sem ele o recurso cuja mensagem foi para a fila de erro ou
/// que foi recebido sem que ela existisse. A mensagem é publicada de novo, e quem a consome ignora o que já tem julgamento.
/// </summary>
public static partial class RepublicarRecursosSemJulgamentoCommandHandler
{
    public static async Task<(Result<int> Resposta, IEnumerable<object> Mensagens)> Handle(
        RepublicarRecursosSemJulgamentoCommand command, IJulgamentosDeRecurso julgamentos,
        IOptions<RepublicacaoDosRecursosSemJulgamentoOptions> opcoes, MetricasDosRecursosSemJulgamento metricas,
        TimeProvider relogio, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(opcoes);
        ArgumentNullException.ThrowIfNull(metricas);
        ArgumentNullException.ThrowIfNull(relogio);
        IReadOnlyList<RecursoSemJulgamento> semJulgamento = await julgamentos.ListarRecursosSemJulgamentoAsync(
            relogio.GetUtcNow() - opcoes.Value.IdadeMinima, opcoes.Value.Limite, cancellationToken).ConfigureAwait(false);
        metricas.AtualizarAmostra(semJulgamento);
        Avisar(semJulgamento, logger);
        return (Result<int>.Success(semJulgamento.Count), [.. semJulgamento.Select(ComoRecursoApresentado)]);
    }

    private static RecursoApresentadoEvent ComoRecursoApresentado(RecursoSemJulgamento recurso) =>
        new(recurso.ProcessoSeletivoId, recurso.RecursoId, recurso.RecebidoEm);

    private static void Avisar(IReadOnlyList<RecursoSemJulgamento> semJulgamento, ILogger logger)
    {
        if (semJulgamento is [RecursoSemJulgamento maisAntigo, ..])
        {
            LogRecursosSemJulgamento(logger, semJulgamento.Count, maisAntigo.RecursoId, maisAntigo.RecebidoEm);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Recursos sem julgamento: {Quantidade}. O mais antigo, {RecursoId}, espera desde {RecebidoEm:O}. Cada um é enviado de novo para julgamento")]
    private static partial void LogRecursosSemJulgamento(ILogger logger, int quantidade, Guid recursoId, DateTimeOffset recebidoEm);
}
