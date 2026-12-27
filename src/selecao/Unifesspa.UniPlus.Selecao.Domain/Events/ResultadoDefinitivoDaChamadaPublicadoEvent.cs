namespace Unifesspa.UniPlus.Selecao.Domain.Events;

using Unifesspa.UniPlus.Kernel.Domain.Events;

/// <summary>Registra a publicação do resultado definitivo de uma chamada.</summary>
public sealed record ResultadoDefinitivoDaChamadaPublicadoEvent(
    Guid ProcessoSeletivoId, Guid ChamadaId, Guid AtoId, DateTimeOffset OccurredOn) : DomainEventBase(OccurredOn);
