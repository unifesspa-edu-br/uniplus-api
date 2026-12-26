namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma participação a criar; a sessão de origem é nula para quem não tinha sessão.</summary>
internal sealed record ParticipanteConferido(Guid AvaliacaoId, Guid? ParticipacaoAnteriorId, SessaoAgendada? SessaoDeOrigem)
{
    /// <summary>Se a participação nova guarda o motivo da remarcação.</summary>
    public bool ExigeMotivo { get; init; }
}

/// <summary>Um registro de presença ou de falta a criar.</summary>
/// <param name="ParticipacaoId">A participação da pessoa.</param>
/// <param name="Numero">O número do registro entre os da participação.</param>
/// <param name="Situacao">Se a pessoa compareceu.</param>
/// <param name="MotivoId">O motivo da falta; nulo na presença.</param>
/// <param name="Corrige">Se o registro corrige o que valia, e por isso leva a justificativa.</param>
public sealed record PresencaConferida(Guid ParticipacaoId, int Numero, SituacaoDaPresenca Situacao, Guid? MotivoId, bool Corrige)
{
    public override string ToString() => nameof(PresencaConferida);
}

/// <summary>As recusas que o momento da sessão traz a cada registro de presença; a nula não se aplica.</summary>
/// <param name="DoRegistroNovo">A recusa do primeiro registro de quem não tem nenhum que valha.</param>
/// <param name="DaFalta">A recusa de todo registro de falta.</param>
internal sealed record RecusasDaSessaoPorRegistro(DomainError? DoRegistroNovo, DomainError? DaFalta);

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
    internal AlteracaoConferida(SessaoAgendada sessao, SessaoPedida pedida, bool exigeMotivo, DateTimeOffset instante) =>
        (SessaoId, VersaoDaSessao, Pedida, ExigeMotivo, Instante) = (sessao.Id, sessao.VersaoDaSessao, pedida, exigeMotivo, instante);

    internal Guid SessaoId { get; }
    internal int VersaoDaSessao { get; }
    internal SessaoPedida Pedida { get; }
    internal bool ExigeMotivo { get; }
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

/// <summary>Os links que passaram por todas as conferências. Só a raiz os cria, e só valem para a sessão como estava então.</summary>
public sealed class LinksConferidos
{
    internal LinksConferidos(SessaoAgendada sessao, LinksAbertos mudam, bool trocaOLinkDaEntrevista, DateTimeOffset instante)
    {
        SessaoId = sessao.Id;
        VersaoDaSessao = sessao.VersaoDaSessao;
        Entrevista = mudam.Entrevista;
        Discussao = mudam.Discussao;
        TrocaOLinkDaEntrevista = trocaOLinkDaEntrevista;
        Instante = instante;
    }

    /// <summary>O link da entrevista a gravar; nulo quando fica como está.</summary>
    public LinkDaSala? Entrevista { get; }

    /// <summary>O link da discussão a gravar; nulo quando fica como está.</summary>
    public LinkDaSala? Discussao { get; }

    internal Guid SessaoId { get; }
    internal int VersaoDaSessao { get; }

    /// <summary>Se a sessão já tinha um link da entrevista, que dá lugar a outro.</summary>
    internal bool TrocaOLinkDaEntrevista { get; }

    internal DateTimeOffset Instante { get; }
}

/// <summary>Os registros de presença que passaram por todas as conferências. Só a raiz os cria, e só valem para a sessão como estava então.</summary>
public sealed class PresencasConferidas
{
    internal PresencasConferidas(SessaoAgendada sessao, IReadOnlyList<PresencaConferida> registros, DateTimeOffset instante) =>
        (SessaoId, VersaoDaSessao, Registros, Instante) = (sessao.Id, sessao.VersaoDaSessao, registros, instante);

    internal Guid SessaoId { get; }
    internal int VersaoDaSessao { get; }
    internal IReadOnlyList<PresencaConferida> Registros { get; }
    internal DateTimeOffset Instante { get; }
}
