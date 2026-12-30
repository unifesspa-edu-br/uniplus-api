namespace Unifesspa.UniPlus.Selecao.Domain.Events;

using Unifesspa.UniPlus.Kernel.Domain.Events;

/// <summary>
/// A sessão de uma pessoa convocada foi definida: ela foi agendada ou incluída, ou a sessão mudou. Leva só a participação e o número
/// do aviso da sessão e a causa do aviso; quem consome lê os dados de novo.
/// </summary>
public sealed record SessaoDoParticipanteDefinidaEvent(Guid ParticipacaoId, int NumeroDoAviso, bool EhAlteracao, DateTimeOffset OccurredOn)
    : DomainEventBase(OccurredOn);
