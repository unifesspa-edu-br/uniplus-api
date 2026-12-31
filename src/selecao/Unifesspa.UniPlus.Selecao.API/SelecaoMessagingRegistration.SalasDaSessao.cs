namespace Unifesspa.UniPlus.Selecao.API;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Wolverine;
using Wolverine.Postgresql;

public static partial class SelecaoMessagingRegistration
{
    /// <summary>Fila dos pedidos de atualização das salas.</summary>
    public const string FilaDasSalasDaSessao = "selecao-salas-da-sessao";

    private static void ConfigurarFilaDasSalasDaSessao(WolverineOptions opts)
    {
        opts.PublishMessage<AtualizarSalasDaSessao>().ToPostgresqlQueue(FilaDasSalasDaSessao)
            .CustomizeOutgoing(AgendarSalasDaSessao);
        opts.PublishMessage<RefazerConvitesDasBancas>().ToPostgresqlQueue(FilaDasSalasDaSessao);
        opts.ListenToPostgresqlQueue(FilaDasSalasDaSessao).UseDurableInbox().MaximumParallelMessages(1);
        opts.Policies.Add<ReentregaDasSalasDaSessao>();
    }

    internal static void AgendarSalasDaSessao(Envelope envelope)
    {
        if (envelope.Message is AtualizarSalasDaSessao { NaoAntesDe: { } data }) envelope.ScheduleAt(data);
    }
}
