namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para pôr pessoas convocadas em uma sessão já marcada, inclusive as que saem de outra sessão da banca.</summary>
/// <param name="Participantes">As pessoas, de 1 a 100, sem repetir.</param>
public sealed record IncluirParticipantesNaSessaoRequest([property: ObrigatorioNoContrato] IReadOnlyList<ParticipanteDaSessaoRequest?>? Participantes);
