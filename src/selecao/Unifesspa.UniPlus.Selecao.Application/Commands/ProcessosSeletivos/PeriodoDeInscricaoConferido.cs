namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a conferência do período de inscrição devolve: o período resolvido, quando há um válido, e as recusas. As duas partes
/// vêm juntas porque o período da fase do cronograma vale mesmo quando o pedido informa início ou fim indevidamente, e a
/// conformidade legal precisa do início dele.
/// </summary>
/// <param name="Periodo">
/// O período resolvido, ou nulo quando não há período válido: o do pedido recusado, o da fase recusado ou a fase sem período.
/// </param>
/// <param name="Recusas">As recusas, na ordem: o início informado, o fim informado e, depois, a do período da fase.</param>
internal sealed record PeriodoDeInscricaoConferido(PeriodoDeInscricaoResolvido? Periodo, IReadOnlyList<FieldError> Recusas);
