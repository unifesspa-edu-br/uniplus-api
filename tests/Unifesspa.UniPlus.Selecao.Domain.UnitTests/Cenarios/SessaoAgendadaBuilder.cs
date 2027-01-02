namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma videoconferência válida de uma pessoa, marcada para 03/02/2027 das 9h às 9h30 em Belém, o primeiro dia permitido.
/// </summary>
internal sealed class SessaoAgendadaBuilder
{
    internal const string Local = "Sala 3 do prédio de teste";
    internal static readonly BancaNaChamada Banca = new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    internal static readonly PessoaDaBanca Autor = new("emissor-de-teste", "conta-de-teste");
    internal static readonly DateTimeOffset Agora = InstanteEmBelem.Em(2027, 2, 1, 12);
    internal static readonly DateTimeOffset Inicio = InstanteEmBelem.Em(2027, 2, 3, 9);
    internal static readonly DateTimeOffset Termino = InstanteEmBelem.Em(2027, 2, 3, 9, 30);
    internal static readonly PrimeiroDiaPermitido PrimeiroDia = PrimeiroDiaDepoisDe(InstanteEmBelem.Em(2027, 2, 2, 23, 59));
    internal static readonly BancaNoHorario BancaCompleta = CriarBancaCompleta();
    internal static readonly RegrasDaChamada RegrasCompletas = new(Guid.NewGuid(), FormaDaSessao.Presencial, PrimeiroDia, BancaCompleta);

    private FormaDaSessao? _forma = FormaDaSessao.Videoconferencia;
    private JanelaDeTempo _periodo = new(Inicio, Termino);
    private string? _local;
    private AvaliacaoNaAgenda[] _avaliacoes = [Avaliacao()];

    internal static AvaliacaoNaAgenda Avaliacao(ParticipacaoNaAgenda? vigente = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Banca.BancaId, Banca.ChamadaId, vigente);

    internal static ParticipantePedido Pedido(AvaliacaoNaAgenda avaliacao) =>
        new(avaliacao.ConvocacaoId, avaliacao.ParticipacaoVigente?.ParticipacaoId);

    /// <summary>A sessão de quem não tem presença nem falta, em pedido sem motivo da remarcação.</summary>
    internal static readonly RemarcacaoDaSessao SemRegistro = new(SituacaoParaRemarcar.Livre, MotivoInformado: false);

    internal static ParticipantesPedidos SemMotivo(IReadOnlyList<ParticipantePedido> participantes) =>
        new(participantes, MotivoInformado: false);

    internal static PrimeiroDiaPermitido PrimeiroDiaDepoisDe(DateTimeOffset fimDoEnvio) =>
        PrimeiroDiaPermitido.DepoisDoEnvio(fimDoEnvio, TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));

    internal SessaoAgendadaBuilder Presencial(string? local = Local)
    {
        (_forma, _local) = (FormaDaSessao.Presencial, local);
        return this;
    }

    internal SessaoAgendadaBuilder SemFormaDeclarada()
    {
        _forma = null;
        return this;
    }

    internal SessaoAgendadaBuilder ComLocal(string? local)
    {
        _local = local;
        return this;
    }

    internal SessaoAgendadaBuilder Das(DateTimeOffset? inicio, DateTimeOffset? termino)
    {
        _periodo = new(inicio, termino);
        return this;
    }

    internal SessaoAgendadaBuilder Com(params AvaliacaoNaAgenda[] avaliacoes)
    {
        _avaliacoes = avaliacoes;
        return this;
    }

    internal SessaoPedida Pedida() => new(_periodo, _local);

    internal RegrasDaChamada Regras() => new(Guid.NewGuid(), _forma, PrimeiroDia, BancaCompleta);

    private static BancaNoHorario CriarBancaCompleta()
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(Banca.BancaId, Autor, TitularidadeNaBanca.Titular,
            FuncaoNaBanca.Presidencia, Agora.AddYears(-1), null);
        designacao.Designar(Guid.NewGuid(), Guid.NewGuid(), Autor, Agora.AddYears(-1));
        return new(new(Banca.BancaId, [designacao], []), null);
    }

    internal Result<AgendamentoConferido> Conferir() => Conferir([.. _avaliacoes.Select(Pedido)]);

    internal Result<AgendamentoConferido> Conferir(IReadOnlyList<ParticipantePedido> participantes) =>
        SessaoAgendada.ConferirAgendamento(Banca, Pedida(), SemMotivo(participantes), _avaliacoes, Regras(), [], Agora);

    internal (SessaoAgendada Sessao, IReadOnlyList<ParticipanteDaSessao> Participantes) Agendar()
    {
        AgendamentoConferido conferido = Conferir().Value ?? throw new InvalidOperationException("O cenário precisa ser aceito.");
        return SessaoAgendada.Agendar(conferido, null, Autor);
    }

    internal SessaoAgendada Build() => Agendar().Sessao;
}
