namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

/// <summary>Uma sessão presencial com as pessoas informadas e os registros de presença já feitos nela.</summary>
internal sealed class PresencasDeTeste
{
    internal static readonly Guid Motivo = Guid.NewGuid();
    internal static readonly Guid OutroMotivo = Guid.NewGuid();
    internal static readonly TextoSensivelCifrado Justificativa = TextoSensivelCifrado.Reidratar([1, 2, 3]);
    private readonly List<PresencaNaSessao> _registros = [];

    internal PresencasDeTeste(int pessoas = 1, bool videoconferencia = false)
    {
        SessaoAgendadaBuilder cenario = new SessaoAgendadaBuilder().Com([.. Enumerable.Range(0, pessoas).Select(_ => Avaliacao())]);
        if (!videoconferencia) cenario.Presencial();
        (Sessao, Participantes) = cenario.Agendar();
    }

    internal SessaoAgendada Sessao { get; }

    /// <summary>O primeiro dia permitido da chamada; o da sessão, até o teste prorrogar o envio.</summary>
    internal PrimeiroDiaPermitido DiaPermitido { get; set; } = PrimeiroDia;

    /// <summary>A tolerância de atraso que valia quando a sessão foi marcada; nula quando não informada.</summary>
    internal int? Tolerancia { get; set; }

    /// <summary>A posição das pessoas sobre quem já há voto que vale.</summary>
    internal HashSet<int> ComVoto { get; } = [];

    /// <summary>A posição das pessoas cujo cadastro tem parecer que vale.</summary>
    internal HashSet<int> ComParecer { get; } = [];

    internal IReadOnlyList<ParticipanteDaSessao> Participantes { get; }

    internal PresencaPedida Presente(int pessoa = 0) => new(Participantes[pessoa].Id, SituacaoDaPresenca.Presente, null);

    internal PresencaPedida Falta(int pessoa = 0, Guid? motivo = null) =>
        new(Participantes[pessoa].Id, SituacaoDaPresenca.Falta, motivo ?? Motivo);

    internal IReadOnlyList<PresencaNaSessao> Vigentes() =>
        [.. PresencaVigente.Entre(_registros.AsQueryable(), Participantes.AsQueryable(), new[] { Sessao }.AsQueryable())];

    internal PresencasLidas Lidas(bool resultadoPublicado = false) => new(
        [.. Participantes.Select((pessoa, posicao) => new PresencaDaParticipacao(pessoa.Id,
            _registros.Where(registro => registro.ParticipacaoId == pessoa.Id).Select(static registro => registro.Numero).DefaultIfEmpty().Max(),
            Vigentes().SingleOrDefault(vigente => vigente.ParticipacaoId == pessoa.Id), ComVoto.Contains(posicao), ComParecer.Contains(posicao)))],
        [Motivo, OutroMotivo], resultadoPublicado, DiaPermitido, Tolerancia);

    internal Result<PresencasConferidas> Conferir(IReadOnlyList<PresencaPedida> pedidas, bool justificada = false,
        DateTimeOffset? agora = null, bool resultadoPublicado = false, params FieldError[] doPedido) =>
        Sessao.ConferirPresencas(new(pedidas, justificada, doPedido), Lidas(resultadoPublicado), agora ?? Inicio);

    internal IReadOnlyList<PresencaNaSessao> Registrar(params PresencaPedida[] pedidas) => Registrar(justificada: false, pedidas);

    internal IReadOnlyList<PresencaNaSessao> Corrigir(params PresencaPedida[] pedidas) => Registrar(justificada: true, pedidas);

    internal PresencaNaSessao RegistrarEm(PresencaPedida pedida, DateTimeOffset instante)
    {
        PresencasConferidas conferidas = Conferir([pedida], agora: instante).Value!;
        PresencaNaSessao registro = Sessao.RegistrarPresencas(conferidas, null, Autor).Single();
        _registros.Add(registro);
        return registro;
    }

    internal PresencaNaSessao CorrigirEm(PresencaPedida pedida, DateTimeOffset instante)
    {
        PresencasConferidas conferidas = Conferir([pedida], justificada: true, agora: instante).Value!;
        PresencaNaSessao registro = Sessao.RegistrarPresencas(conferidas, Justificativa, Autor).Single();
        _registros.Add(registro);
        return registro;
    }

    private IReadOnlyList<PresencaNaSessao> Registrar(bool justificada, PresencaPedida[] pedidas)
    {
        PresencasConferidas conferidas = Conferir(pedidas, justificada).Value ?? throw new InvalidOperationException("O cenário precisa ser aceito.");
        IReadOnlyList<PresencaNaSessao> novas = Sessao.RegistrarPresencas(conferidas, justificada ? Justificativa : null, Autor);
        _registros.AddRange(novas);
        return novas;
    }
}
