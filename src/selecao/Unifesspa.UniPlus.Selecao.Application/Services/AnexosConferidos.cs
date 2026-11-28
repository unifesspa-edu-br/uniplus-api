namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Domain.ValueObjects;

using Kernel.Results;

/// <summary>
/// O que a conferência dos anexos do pedido devolve: os anexos aceitos, já com a identidade do que continua, e as recusas de
/// quantidade e de cada anexo. As duas partes vêm juntas porque um anexo recusado não impede conferir os demais, nem o que
/// depende só dos aceitos, como a repetição.
/// </summary>
/// <param name="Aceitos">Os anexos sem recusa, na ordem do pedido; na versão que herda os anexos, os vigentes.</param>
/// <param name="Recusas">As recusas, na ordem: a quantidade e, depois, cada anexo na posição do pedido.</param>
public sealed record AnexosConferidos(IReadOnlyList<AnexoDoEdital> Aceitos, IReadOnlyList<FieldError> Recusas)
{
    public bool SemRecusa => Recusas.Count == 0;
}
