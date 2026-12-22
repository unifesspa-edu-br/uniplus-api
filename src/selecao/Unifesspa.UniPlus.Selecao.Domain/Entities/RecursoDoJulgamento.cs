namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>Uma decisão recorrida que o julgamento reúne. Recursos contra a mesma decisão são julgados juntos.</summary>
public sealed class RecursoDoJulgamento : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid DecisaoRecorridaId { get; private init; }

    private RecursoDoJulgamento() { }

    public static RecursoDoJulgamento Criar(Guid julgamentoId, Guid decisaoRecorridaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(decisaoRecorridaId, Guid.Empty);
        return new() { JulgamentoId = julgamentoId, DecisaoRecorridaId = decisaoRecorridaId };
    }
}
