namespace Unifesspa.UniPlus.Selecao.Domain.Events;

using Unifesspa.UniPlus.Kernel.Domain.Events;

/// <summary>
/// Uma versão nova do recurso foi gravada, na apresentação ou na alteração. Só leva identificadores e o instante, nunca dado
/// pessoal: quem consome consulta o recurso.
/// </summary>
public sealed record RecursoApresentadoEvent(
    Guid ProcessoSeletivoId,
    Guid RecursoId,
    DateTimeOffset OccurredOn) : DomainEventBase(OccurredOn);
