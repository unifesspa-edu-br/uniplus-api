namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para pôr pessoas convocadas em uma sessão já marcada, inclusive as que saem de outra sessão da banca.</summary>
/// <param name="Participantes">As pessoas, de 1 a 100, sem repetir.</param>
/// <param name="MotivoDaRemarcacao">Por que se remarca quem já tem presença registrada, com até 500 caracteres. Obrigatório só quando o pedido remarca essa pessoa; fora disso, é recusado.</param>
public sealed record IncluirParticipantesNaSessaoRequest(
    [property: ObrigatorioNoContrato] IReadOnlyList<ParticipanteDaSessaoRequest?>? Participantes,
    string? MotivoDaRemarcacao = null);
