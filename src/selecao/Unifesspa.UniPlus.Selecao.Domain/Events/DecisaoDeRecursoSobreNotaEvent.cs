namespace Unifesspa.UniPlus.Selecao.Domain.Events;

using Unifesspa.UniPlus.Kernel.Domain.Events;

/// <summary>Uma decisão sobre proposta com notas foi gravada.</summary>
public sealed record DecisaoDeRecursoSobreNotaEvent(
    Guid ProcessoSeletivoId, Guid JulgamentoId, Guid DecisaoId, DateTimeOffset DecididaEm) : DomainEventBase(DecididaEm);
