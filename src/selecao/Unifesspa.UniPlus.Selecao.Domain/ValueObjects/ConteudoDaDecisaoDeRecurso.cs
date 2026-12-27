namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que quem decide o recurso informa na decisão: o motivo, a justificativa e os itens do edital descumpridos.</summary>
public sealed class ConteudoDaDecisaoDeRecurso
{
    public ConteudoDaDecisaoDeRecurso(Guid motivoId, TextoSensivelCifrado justificativa, ItensDoEditalDescumpridos itensDescumpridos)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(itensDescumpridos);
        (MotivoId, Justificativa, ItensDescumpridos) = (motivoId, justificativa, itensDescumpridos);
    }

    public Guid MotivoId { get; }
    public TextoSensivelCifrado Justificativa { get; }
    public ItensDoEditalDescumpridos ItensDescumpridos { get; }
}
