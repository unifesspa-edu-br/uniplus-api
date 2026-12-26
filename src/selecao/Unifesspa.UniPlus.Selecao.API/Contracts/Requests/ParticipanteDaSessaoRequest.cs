namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Uma pessoa convocada que o pedido põe na sessão.</summary>
/// <param name="ConvocacaoId">A convocação da pessoa.</param>
/// <param name="ParticipacaoAnteriorId">A participação que a pessoa tem hoje em outra sessão; só vai para quem já tem sessão.</param>
public sealed record ParticipanteDaSessaoRequest([property: ObrigatorioNoContrato] Guid? ConvocacaoId, Guid? ParticipacaoAnteriorId)
{
    /// <summary>
    /// Os participantes do pedido, na mesma ordem. O item nulo ou sem convocação fica com o identificador vazio, que não é de nenhuma
    /// convocação e é recusado no lugar dele, sem mudar a posição dos demais.
    /// </summary>
    internal static IReadOnlyList<ParticipantePedido>? ParaOComando(IReadOnlyList<ParticipanteDaSessaoRequest?>? participantes) =>
        participantes is null
            ? null
            : [.. participantes.Select(static item => new ParticipantePedido(item?.ConvocacaoId ?? Guid.Empty, item?.ParticipacaoAnteriorId))];
}
