namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Põe pessoas convocadas em uma sessão já marcada, inclusive as que saem de outra sessão da banca.</summary>
public sealed record IncluirParticipantesNaSessaoCommand(
    SessaoAAlterar Sessao, IReadOnlyList<ParticipantePedido>? Participantes, string? MotivoDaRemarcacao = null)
    : ICommand<Result<SessaoDaBancaGravadaDto>>
{
    public override string ToString() => nameof(IncluirParticipantesNaSessaoCommand);
}
