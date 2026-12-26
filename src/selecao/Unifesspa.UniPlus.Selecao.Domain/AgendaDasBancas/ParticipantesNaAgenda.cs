namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>A banca, na chamada, em que a sessão acontece.</summary>
public sealed record BancaNaChamada(Guid ProcessoSeletivoId, Guid BancaId, Guid ChamadaId);

/// <summary>Uma convocação que o pedido põe na sessão.</summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="ParticipacaoAnteriorId">A participação que ela deixa, na troca de sessão; nula para quem não tem sessão.</param>
public sealed record ParticipantePedido(Guid ConvocacaoId, Guid? ParticipacaoAnteriorId);

/// <summary>As convocações do pedido e se ele traz o motivo da remarcação.</summary>
public sealed record ParticipantesPedidos(IReadOnlyList<ParticipantePedido> Todos, bool MotivoInformado);

/// <summary>Se alguém da sessão pode ser remarcado, pela situação mais restritiva, e se o pedido traz o motivo.</summary>
public sealed record RemarcacaoDaSessao(SituacaoParaRemarcar Situacao, bool MotivoInformado);

/// <summary>A avaliação da convocação, como foi lida depois da trava, e a participação vigente dela; nula para quem não tem sessão.</summary>
public sealed record AvaliacaoNaAgenda(Guid AvaliacaoId, Guid ConvocacaoId, Guid BancaId, Guid ChamadaId, ParticipacaoNaAgenda? ParticipacaoVigente);

/// <summary>Uma participação e a sessão dela, travada para gravação, porque a saída da pessoa também a altera.</summary>
public sealed record ParticipacaoNaAgenda(Guid ParticipacaoId, SessaoAgendada Sessao)
{
    /// <summary>O que o registro da banca nesta participação permite ao marcar a pessoa em outra sessão.</summary>
    public SituacaoParaRemarcar ParaRemarcar { get; init; }
}
