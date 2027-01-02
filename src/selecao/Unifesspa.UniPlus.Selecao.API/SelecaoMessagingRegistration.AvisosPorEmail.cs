namespace Unifesspa.UniPlus.Selecao.API;

using Unifesspa.UniPlus.Selecao.Domain.Events;

using Wolverine;
using Wolverine.Postgresql;

public static partial class SelecaoMessagingRegistration
{
    private static void ConfigurarAvisosPorEmail(WolverineOptions opts)
    {
        ConfigurarFilaDoAvisoDaSessao(opts);

        // O aviso da pré-análise não tem fila, porque quem o dispara é a rotina: só precisa da transação.
        opts.Policies.Add<TransacaoDoAvisoDaPreAnalise>();
    }

    /// <summary>
    /// O pedido de aviso sai na transação que gravou a agenda. Cada réplica trata um por vez: os avisos da mesma sessão disputam a
    /// mesma linha. Sem mensagem agendada.
    /// </summary>
    private static void ConfigurarFilaDoAvisoDaSessao(WolverineOptions opts)
    {
        opts.PublishMessage<SessaoDoParticipanteDefinidaEvent>().ToPostgresqlQueue(FilaDoAvisoDaSessao);
        opts.ListenToPostgresqlQueue(FilaDoAvisoDaSessao).MaximumParallelMessages(1);
        opts.Policies.Add<TransacaoDoAvisoDaSessao>();
        opts.Policies.Add<ReentregaDoAvisoDaSessao>();
    }
}
