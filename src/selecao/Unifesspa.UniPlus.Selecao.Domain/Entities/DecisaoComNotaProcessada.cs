namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>Registra o processamento de uma decisão de recurso cuja proposta tem nota.</summary>
public sealed class DecisaoComNotaProcessada : IForensicEntity
{
    public Guid DecisaoId { get; private init; }

    Guid IIdentificavel.Id => DecisaoId;

    private DecisaoComNotaProcessada() { }

    public static DecisaoComNotaProcessada Registrar(Guid decisaoId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(decisaoId, Guid.Empty);
        return new DecisaoComNotaProcessada { DecisaoId = decisaoId };
    }
}
