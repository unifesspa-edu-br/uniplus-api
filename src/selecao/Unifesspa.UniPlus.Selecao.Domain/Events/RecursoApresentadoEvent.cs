namespace Unifesspa.UniPlus.Selecao.Domain.Events;

using Unifesspa.UniPlus.Kernel.Domain.Events;

/// <summary>
/// Uma versão nova do recurso foi gravada, na apresentação ou na alteração. Só leva identificadores e o instante, nunca dado
/// pessoal: quem consome consulta o recurso. Também é publicado de novo para o recurso que ficou sem julgamento, e por isso
/// quem consome tem de aceitar a repetição.
/// </summary>
public sealed record RecursoApresentadoEvent(
    Guid ProcessoSeletivoId,
    Guid RecursoId,
    DateTimeOffset OccurredOn) : DomainEventBase(OccurredOn);
