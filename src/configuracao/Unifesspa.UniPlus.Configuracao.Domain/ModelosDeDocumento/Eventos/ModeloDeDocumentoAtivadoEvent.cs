namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

using Unifesspa.UniPlus.Kernel.Domain.Events;

public sealed record ModeloDeDocumentoAtivadoEvent(Guid ModeloId, DateTimeOffset OccurredOn) : DomainEventBase(OccurredOn);
