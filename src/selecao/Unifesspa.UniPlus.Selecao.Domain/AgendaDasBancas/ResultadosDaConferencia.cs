namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma participação a criar; a sessão de origem é nula para quem não tinha sessão.</summary>
internal sealed record ParticipanteConferido(Guid AvaliacaoId, Guid? ParticipacaoAnteriorId, SessaoAgendada? SessaoDeOrigem);

/// <summary>O agendamento que passou por todas as conferências. Só a raiz o cria.</summary>
public sealed class AgendamentoConferido
{
    internal AgendamentoConferido(BancaNaChamada banca, RegrasDaChamada regras, SessaoPedida pedida,
        IReadOnlyList<ParticipanteConferido> participantes, DateTimeOffset instante)
    {
        Banca = banca;
        VersaoConfiguracaoId = regras.VersaoConfiguracaoId;
        Forma = regras.Forma!.Value;
        Pedida = pedida;
        Participantes = participantes;
        Instante = instante;
    }

    internal BancaNaChamada Banca { get; }
    internal Guid VersaoConfiguracaoId { get; }
    internal FormaDaSessao Forma { get; }
    internal SessaoPedida Pedida { get; }
    internal IReadOnlyList<ParticipanteConferido> Participantes { get; }
    internal DateTimeOffset Instante { get; }
}

/// <summary>A alteração que passou por todas as conferências. Só a raiz a cria, e só vale para a sessão como estava então.</summary>
public sealed class AlteracaoConferida
{
    internal AlteracaoConferida(SessaoAgendada sessao, SessaoPedida pedida, DateTimeOffset instante) =>
        (SessaoId, VersaoDaSessao, Pedida, Instante) = (sessao.Id, sessao.VersaoDaSessao, pedida, instante);

    internal Guid SessaoId { get; }
    internal int VersaoDaSessao { get; }
    internal SessaoPedida Pedida { get; }
    internal DateTimeOffset Instante { get; }
}

/// <summary>A inclusão que passou por todas as conferências. Só a raiz a cria, e só vale para a sessão como estava então.</summary>
public sealed class InclusaoConferida
{
    internal InclusaoConferida(SessaoAgendada sessao, IReadOnlyList<ParticipanteConferido> participantes, DateTimeOffset instante) =>
        (SessaoId, VersaoDaSessao, Participantes, Instante) = (sessao.Id, sessao.VersaoDaSessao, participantes, instante);

    internal Guid SessaoId { get; }
    internal int VersaoDaSessao { get; }
    internal IReadOnlyList<ParticipanteConferido> Participantes { get; }
    internal DateTimeOffset Instante { get; }
}
