namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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

    internal RegistroDaBancaNaParticipacao? DaBanca(Guid participacaoId) =>
        Vigentes.SingleOrDefault(vigente => vigente.ParticipacaoId == participacaoId) is { } registro
            ? new(participacaoId, registro.Situacao, ComVoto.Contains(participacaoId), ComParecer.Contains(participacaoId))
            : null;

    internal AvaliacaoNaAgenda ComORegistro(AvaliacaoNaAgenda avaliacao) => avaliacao.ParticipacaoVigente is { } vigente
        ? avaliacao with
        {
            ParticipacaoVigente = vigente with
            {
                ParaRemarcar = DaBanca(vigente.ParticipacaoId)?.ParaRemarcar ?? SituacaoParaRemarcar.Livre,
            },
        }
        : avaliacao;

    internal void Responder(IAgendaDasBancasRepository agenda)
    {
        agenda.AdicionarPresencasAsync(Arg.Do<IReadOnlyCollection<PresencaNaSessao>>(Registros.AddRange), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        agenda.ListarRegistrosDaSessaoAsync(default, default).ReturnsForAnyArgs(chamada =>
            [.. DaSessao(chamada.Arg<Guid>()).Select(participante => DaBanca(participante.Id)).OfType<RegistroDaBancaNaParticipacao>()]);
        agenda.ListarPresencasAsync(default, default!, default).ReturnsForAnyArgs(chamada =>
            [.. DaSessao(chamada.Arg<Guid>()).Where(participante => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(participante.Id))
                .Select(participante => new PresencaDaParticipacao(participante.Id,
                    Registros.Where(registro => registro.ParticipacaoId == participante.Id).Select(registro => registro.Numero).DefaultIfEmpty().Max(),
                    Vigentes.SingleOrDefault(vigente => vigente.ParticipacaoId == participante.Id),
                    ComVoto.Contains(participante.Id), ComParecer.Contains(participante.Id)))]);
        agenda.ListarAvaliacoesDaSessaoAsync(default!, default).ReturnsForAnyArgs(
            chamada => [.. _participantes.Where(p => chamada.Arg<IReadOnlyCollection<Guid>>().Contains(p.SessaoId))
                .Select(static participante => participante.AvaliacaoId).Distinct()]);
    }

    private IEnumerable<ParticipanteDaSessao> DaSessao(Guid sessaoId) => _participantes.Where(participante => participante.SessaoId == sessaoId);
}
