namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using System.Diagnostics.Metrics;
using System.Text.Json;

using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma pessoa numa sessão por videoconferência, com o e-mail informado na inscrição e o processo divulgado.</summary>
internal sealed class CenarioDoAvisoDaSessao : IDisposable
{
    internal const string Endereco = "candidata@example.org";
    internal const string Processo = "Processo Seletivo de Teste 2027";
    internal const string Agendamentos = "https://uniplus.example.org/portal/meus-agendamentos";
    private readonly MetricasDoAvisoDaSessao _metricas = new();
    private readonly MeterListener _ouvinte = new();
    private readonly ICertameDivulgadoRepository _certames = Substitute.For<ICertameDivulgadoRepository>();
    private readonly ILeitorDasRespostasDasInscricoes _respostas = Substitute.For<ILeitorDasRespostasDasInscricoes>();
    private readonly ParametrosDaEntrevistaEmMemoria _parametros = new([]);
    private long _semEndereco;
    private long _semPaginaDeAgendamentos;

    internal CenarioDoAvisoDaSessao()
    {
        Participacao = new(Guid.CreateVersion7(), Guid.CreateVersion7(), Vigente: true, TemParticipacaoAnterior: false, Sessao(), []);
        Banca.Processos.ObterVersoesAsync(Banca.Banca.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([Banca.VersaoDaChamada]);
        _certames.ObterNomesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, string> { [Banca.Banca.ProcessoSeletivoId] = Processo });
        InformarEmail(JsonSerializer.SerializeToElement(Endereco));
        PrepararAgenda();
        EscutarAsMetricas();
    }

    internal CenarioDaAgendaDeTeste Banca { get; } = new("VIDEOCONFERENCIA");
    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();
    internal PedidosDeEmailEmMemoria Pedidos { get; } = new();
    internal LoggerCapturadoDeTeste<DestinatarioDoAvisoDaSessao> Registro { get; } = new();
    internal LoggerCapturadoDeTeste<AvisoDaSessaoDoParticipante> RegistroDoAviso { get; } = new();
    internal AvisoDaSessaoOptions Opcoes { get; } = new() { EnderecoDosAgendamentos = Agendamentos };
    internal ParticipacaoParaAvisar Participacao { get; set; }
    internal long SemEndereco => Interlocked.Read(ref _semEndereco);
    internal long SemPaginaDeAgendamentos => Interlocked.Read(ref _semPaginaDeAgendamentos);
    private bool EhAlteracao { get; set; }

    /// <summary>A sessão muda: o número do aviso cresce e o aviso passa a ser de alteração.</summary>
    internal void Alterar()
    {
        EhAlteracao = true;
        SessaoParaAvisar sessao = Participacao.Sessao;
        Participacao = Participacao with
        {
            Sessao = sessao with
            {
                IniciaEm = sessao.IniciaEm.AddHours(1),
                TerminaEm = sessao.TerminaEm.AddHours(1),
                NumeroDoAviso = sessao.NumeroDoAviso + 1,
            },
        };
    }

    internal void DefinirTolerancia(int minutos, DateTimeOffset instante) => _parametros.Definicoes.Add(
        DefinicaoDosParametrosDaEntrevista.Registrar(Banca.Banca.ProcessoSeletivoId, Banca.Banca.BancaId, _parametros.Definicoes.LastOrDefault(),
            ParametrosDaEntrevista.Conferir(30, minutos, null, null, null).Value!, CenarioDaAgendaDeTeste.Presidencia, instante));

    /// <summary>A pessoa vai para outra sessão; a participação que ela tinha fica entre as anteriores.</summary>
    internal void Remarcar() => Participacao = Participacao with
    {
        ParticipacaoId = Guid.CreateVersion7(),
        TemParticipacaoAnterior = true,
        Sessao = Participacao.Sessao with { NumeroDoAviso = 1 },
        Anteriores = [.. Participacao.Anteriores, new(Participacao.ParticipacaoId, Participacao.Sessao.NumeroDoAviso)],
    };

    internal void InformarEmail(JsonElement? resposta) =>
        _respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns([new RespostasLidas(Participacao.InscricaoId, 1, Formulario(resposta))]);

    internal Guid PedidoDoAvisoAtual() =>
        AvisoDaSessaoDoParticipante.Identificador(Participacao.ParticipacaoId, Participacao.Sessao.NumeroDoAviso);

    internal SessaoDoParticipanteDefinidaEvent Evento() =>
        new(Participacao.ParticipacaoId, Participacao.Sessao.NumeroDoAviso, EhAlteracao, CenarioDaAgendaDeTeste.Instante);

    internal Task<IReadOnlyList<EntregarEmail>> AvisarAsync(SessaoDoParticipanteDefinidaEvent? evento = null) =>
        Aviso().AvisarAsync(evento ?? Evento(), CancellationToken.None);

    public void Dispose()
    {
        _ouvinte.Dispose();
        _metricas.Dispose();
    }

    private AvisoDaSessaoDoParticipante Aviso() => new(
        Agenda,
        new(_respostas, _metricas, Registro),
        new(_certames, new(Banca.Processos, Banca.Codecs, _parametros),
            Options.Create(Opcoes)),
        Pedidos, Options.Create(Opcoes), _metricas, RegistroDoAviso);

    private SessaoParaAvisar Sessao() => new(
        Banca.Banca.ProcessoSeletivoId, Banca.Banca.BancaId, FormaDaSessao.Videoconferencia,
        CenarioDaAgendaDeTeste.Inicio, CenarioDaAgendaDeTeste.Termino, CenarioDaAgendaDeTeste.Instante, 1);

    private void PrepararAgenda()
    {
        Agenda.ObterSessaoDaParticipacaoAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new SessaoDaParticipacao(Guid.CreateVersion7(), Banca.Banca.BancaId));
        Agenda.ObterParaAvisarAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(_ => Participacao);
    }

    private void EscutarAsMetricas()
    {
        _ouvinte.InstrumentPublished = (instrumento, ouvinte) =>
        {
            if (instrumento.Meter == _metricas.Medidor) ouvinte.EnableMeasurementEvents(instrumento);
        };
        _ouvinte.SetMeasurementEventCallback<long>((instrumento, valor, _, _) =>
        {
            if (instrumento.Name == "uniplus.selecao.avisos_da_sessao_sem_endereco") Interlocked.Add(ref _semEndereco, valor);
            if (instrumento.Name == "uniplus.selecao.avisos_da_sessao_sem_pagina_de_agendamentos") Interlocked.Add(ref _semPaginaDeAgendamentos, valor);
        });
        _ouvinte.Start();
    }

    private static FormularioDaInscricao Formulario(JsonElement? email)
    {
        Dictionary<string, JsonElement> respostas = [];
        if (email is { } resposta) respostas["EMAIL"] = resposta;
        return FormularioDaInscricao.Reidratar(Guid.CreateVersion7(),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), respostas,
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(), []),
            new Dictionary<string, JsonElement>(), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio);
    }
}
