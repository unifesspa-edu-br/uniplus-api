namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// As conferências das convocações do pedido. A repetição de uma convocação só é recusada como repetição; a que não é da banca na
/// chamada não passa pelas conferências da participação; e a participação que mudou não passa pela da sessão de origem.
/// </summary>
internal sealed class ConferenciaDosParticipantes
{
    private readonly IReadOnlyList<ConvocacaoNoPedido> _todas;
    private readonly IReadOnlyList<ConvocacaoNoPedido> _aConferir;

    private ConferenciaDosParticipantes(IReadOnlyList<ConvocacaoNoPedido> todas, bool avaliacoesLidas)
    {
        _todas = todas;
        _aConferir = avaliacoesLidas ? [.. todas.Where(convocacao => !convocacao.Repetida)] : [];
    }

    /// <param name="banca">A banca e a chamada da sessão.</param>
    /// <param name="pedidos">As convocações, na ordem do pedido.</param>
    /// <param name="avaliacoes">As avaliações lidas; nula quando a quantidade ou a chamada foi recusada, e só a repetição se confere.</param>
    internal static ConferenciaDosParticipantes De(
        BancaNaChamada banca, IReadOnlyList<ParticipantePedido> pedidos, IReadOnlyCollection<AvaliacaoNaAgenda>? avaliacoes)
    {
        ArgumentNullException.ThrowIfNull(banca);
        ArgumentNullException.ThrowIfNull(pedidos);
        HashSet<Guid> vistas = [];
        return new([.. pedidos.Select((pedido, posicao) => new ConvocacaoNoPedido(posicao, pedido,
            avaliacoes?.FirstOrDefault(avaliacao => EhDa(avaliacao, pedido.ConvocacaoId, banca)), Repetida: !vistas.Add(pedido.ConvocacaoId)))],
            avaliacoes is not null);
    }

    internal IEnumerable<FieldError> Repetidas() =>
        _todas.Where(convocacao => convocacao.Repetida)
            .Select(convocacao => new FieldError(convocacao.CampoDaConvocacao, SessaoDaBancaErrors.ConvocacaoRepetida()));

    internal IEnumerable<FieldError> ForaDaChamada() =>
        _aConferir.Where(convocacao => convocacao.Avaliacao is null)
            .Select(convocacao => new FieldError(convocacao.CampoDaConvocacao, SessaoDaBancaErrors.ParticipanteForaDaChamada()));

    /// <summary>
    /// Quantas pessoas a sessão teria, contando as que já saíram dela, porque quem saiu conhece o link. A mesma convocação que volta
    /// conta uma só vez.
    /// </summary>
    internal int PessoasDaSessao(IReadOnlyCollection<Guid> convocacoesQueJaParticiparam) =>
        _aConferir.Select(convocacao => convocacao.Pedido.ConvocacaoId).Union(convocacoesQueJaParticiparam).Count();

    internal IEnumerable<FieldError> ComParticipacaoQueMudou() =>
        from convocacao in _aConferir
        where convocacao.ParticipacaoMudou
        select new FieldError(convocacao.CampoDaParticipacao, convocacao.Pedido.ParticipacaoAnteriorId is null
            ? SessaoDaBancaErrors.JaTemSessao() : SessaoDaBancaErrors.ParticipacaoCitadaNaoVigente());

    /// <param name="destino">A sessão que recebe as pessoas; nula ao agendar uma nova.</param>
    /// <param name="agora">O instante da operação.</param>
    internal IEnumerable<FieldError> Indisponiveis(SessaoAgendada? destino, DateTimeOffset agora) =>
        from convocacao in _aConferir
        where !convocacao.ParticipacaoMudou && convocacao.SessaoDeOrigem is not null
        let recusa = convocacao.SessaoDeOrigem!.Id == destino?.Id
            ? SessaoDaBancaErrors.JaEstaNaSessao()
            : convocacao.SessaoDeOrigem.RecusaParaRemarcar(convocacao.Avaliacao!.ParticipacaoVigente!.ParaRemarcar, agora)
        where recusa is not null
        select new FieldError(convocacao.CampoDaParticipacao, recusa);

    /// <summary>A situação de cada pessoa que o pedido remarca, nula quando não se sabe. Sem as avaliações lidas, nada se sabe.</summary>
    /// <param name="destino">A sessão que recebe as pessoas, onde quem já está não é remarcado; nula ao agendar uma nova.</param>
    internal IReadOnlyCollection<SituacaoParaRemarcar?> ParaRemarcar(SessaoAgendada? destino) => _aConferir.Count == 0
        ? [null]
        : [.. _aConferir.Select(convocacao => convocacao.ParaRemarcar(destino))];

    internal IReadOnlyList<ParticipanteConferido> Aceitos() => _todas.Count == 0 || _aConferir.Count != _todas.Count
        ? throw new InvalidOperationException("O pedido sem recusa precisa ter participantes, com as avaliações lidas.")
        : [.. _aConferir.Select(static convocacao =>
            new ParticipanteConferido(convocacao.Avaliacao!.AvaliacaoId, convocacao.Pedido.ParticipacaoAnteriorId, convocacao.SessaoDeOrigem)
            {
                ExigeMotivo = convocacao.ParaRemarcar(destino: null) == SituacaoParaRemarcar.ExigeMotivo,
            })];

    private static bool EhDa(AvaliacaoNaAgenda avaliacao, Guid convocacaoId, BancaNaChamada banca) =>
        avaliacao.ConvocacaoId == convocacaoId && avaliacao.BancaId == banca.BancaId && avaliacao.ChamadaId == banca.ChamadaId;

    private sealed record ConvocacaoNoPedido(int Posicao, ParticipantePedido Pedido, AvaliacaoNaAgenda? Avaliacao, bool Repetida)
    {
        internal string CampoDaConvocacao => $"participantes[{Posicao}].convocacaoId";

        internal string CampoDaParticipacao => $"participantes[{Posicao}].participacaoAnteriorId";

        internal SessaoAgendada? SessaoDeOrigem => Avaliacao?.ParticipacaoVigente?.Sessao;

        internal bool ParticipacaoMudou => Avaliacao is not null && Pedido.ParticipacaoAnteriorId != Avaliacao.ParticipacaoVigente?.ParticipacaoId;

        internal SituacaoParaRemarcar? ParaRemarcar(SessaoAgendada? destino)
        {
            if (Avaliacao is null || ParticipacaoMudou)
            {
                return null;
            }

            return Avaliacao.ParticipacaoVigente is { } atual && atual.Sessao.Id != destino?.Id
                ? atual.ParaRemarcar
                : SituacaoParaRemarcar.Livre;
        }
    }
}
