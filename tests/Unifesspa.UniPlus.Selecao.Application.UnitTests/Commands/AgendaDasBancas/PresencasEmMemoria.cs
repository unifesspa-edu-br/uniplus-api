namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Os registros de presença das sessões de um cenário, guardados em memória, com a regra do domínio dizendo quais valem.</summary>
internal sealed class PresencasEmMemoria
{
    private readonly List<SessaoAgendada> _sessoes = [];
    private readonly List<ParticipanteDaSessao> _participantes = [];

    /// <summary>Todos os registros gravados, na ordem.</summary>
    internal List<PresencaNaSessao> Registros { get; } = [];

    /// <summary>As participações de quem já tem voto que vale sobre o cadastro.</summary>
    internal HashSet<Guid> ComVoto { get; } = [];

    /// <summary>As participações de quem já tem parecer que vale.</summary>
    internal HashSet<Guid> ComParecer { get; } = [];

    internal IReadOnlyList<PresencaNaSessao> Vigentes =>
        [.. PresencaVigente.Entre(Registros.AsQueryable(), _participantes.AsQueryable(), _sessoes.AsQueryable())];

    internal void Acompanhar(SessaoAgendada sessao, IReadOnlyList<ParticipanteDaSessao> participantes)
    {
        _sessoes.Add(sessao);
        _participantes.AddRange(participantes);
    }

    internal bool TemFalta(Guid participacaoId) =>
        Vigentes.Any(vigente => vigente.ParticipacaoId == participacaoId && vigente.Situacao == SituacaoDaPresenca.Falta);

    internal AvaliacaoNaAgenda ComAFalta(AvaliacaoNaAgenda avaliacao) => avaliacao.ParticipacaoVigente is { } vigente
        ? avaliacao with { ParticipacaoVigente = vigente with { FaltaVigente = TemFalta(vigente.ParticipacaoId) } }
        : avaliacao;

    internal void Responder(IAgendaDasBancasRepository agenda)
    {
        agenda.Adicionar(Arg.Do<IReadOnlyCollection<PresencaNaSessao>>(Registros.AddRange));
        agenda.HaFaltaVigenteAsync(default, default).ReturnsForAnyArgs(
            chamada => DaSessao(chamada.Arg<Guid>()).Any(participante => TemFalta(participante.Id)));
        agenda.ListarPresencasAsync(default, default!, default).ReturnsForAnyArgs(chamada =>
            [.. DaSessao(chamada.Arg<Guid>()).Where(participante => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(participante.Id))
                .Select(participante => new PresencaDaParticipacao(participante.Id,
                    Registros.Where(registro => registro.ParticipacaoId == participante.Id).Select(registro => registro.Numero).DefaultIfEmpty().Max(),
                    Vigentes.SingleOrDefault(vigente => vigente.ParticipacaoId == participante.Id),
                    ComVoto.Contains(participante.Id), ComParecer.Contains(participante.Id)))]);
        agenda.ListarAvaliacoesDaSessaoAsync(default, default).ReturnsForAnyArgs(
            chamada => [.. DaSessao(chamada.Arg<Guid>()).Select(static participante => participante.AvaliacaoId)]);
    }

    private IEnumerable<ParticipanteDaSessao> DaSessao(Guid sessaoId) => _participantes.Where(participante => participante.SessaoId == sessaoId);
}
