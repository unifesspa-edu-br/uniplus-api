namespace Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

using Unifesspa.UniPlus.Kernel.Domain.Events;

public sealed record ArquivoDoModeloConfirmadoEvent(Guid ModeloId, Guid ArquivoId, DateTimeOffset OccurredOn) : DomainEventBase(OccurredOn);
