namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A banca, na chamada, em que a sessão acontece.</summary>
public sealed record BancaNaChamada(Guid ProcessoSeletivoId, Guid BancaId, Guid ChamadaId);

/// <summary>Uma convocação que o pedido põe na sessão.</summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="ParticipacaoAnteriorId">A participação que ela deixa, na troca de sessão; nula para quem não tem sessão.</param>
public sealed record ParticipantePedido(Guid ConvocacaoId, Guid? ParticipacaoAnteriorId);

/// <summary>A avaliação da convocação, como foi lida depois da trava, e a participação vigente dela; nula para quem não tem sessão.</summary>
public sealed record AvaliacaoNaAgenda(Guid AvaliacaoId, Guid ConvocacaoId, Guid BancaId, Guid ChamadaId, ParticipacaoNaAgenda? ParticipacaoVigente);

/// <summary>Uma participação e a sessão dela, travada para gravação, porque a saída da pessoa também a altera.</summary>
public sealed record ParticipacaoNaAgenda(Guid ParticipacaoId, SessaoAgendada Sessao)
{
    /// <summary>Se o registro que vale na participação é de falta: enquanto valer, a pessoa não é marcada em outra sessão.</summary>
    public bool FaltaVigente { get; init; }
}
