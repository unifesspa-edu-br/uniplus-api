namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para pôr pessoas convocadas em uma sessão já marcada, inclusive as que saem de outra sessão da banca.</summary>
/// <param name="Participantes">As pessoas, de 1 a 100, sem repetir.</param>
/// <param name="MotivoDaRemarcacao">Por que se remarca quem já tem presença registrada, com até 500 caracteres. Obrigatório só quando o pedido remarca essa pessoa; fora disso, é recusado.</param>
public sealed record IncluirParticipantesNaSessaoRequest(
    [property: ObrigatorioNoContrato] IReadOnlyList<ParticipanteDaSessaoRequest?>? Participantes,
    [property: TamanhoMaximoNoContrato(500)]
    [property: Description("Informe o motivo da remarcação se houver pessoa com presença registrada e sem voto ou parecer vigente. A falta impede a remarcação. Não envie o motivo quando ele não se aplicar. Limite de 500 caracteres.")]
    string? MotivoDaRemarcacao = null)
{
    public override string ToString() => nameof(IncluirParticipantesNaSessaoRequest);
}
