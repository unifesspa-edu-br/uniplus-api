namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

/// <summary>O pedido de incluir já lido, com as recusas que ele tem por si, sem consultar o banco.</summary>
internal sealed record PedidoDeInclusao(SessaoAAlterar Alvo, ParticipantesNoPedido Participantes, IReadOnlyList<FieldError> Recusas)
{
    public override string ToString() => nameof(PedidoDeInclusao);

    internal static PedidoDeInclusao De(IncluirParticipantesNaSessaoCommand command)
    {
        ParticipantesNoPedido participantes = ParticipantesNoPedido.De(command.Participantes);
        return new(command.Sessao, participantes,
            [.. participantes.Recusas, .. PreparoDoMotivoDaRemarcacao.Recusas(command.MotivoDaRemarcacao)]);
    }
}
