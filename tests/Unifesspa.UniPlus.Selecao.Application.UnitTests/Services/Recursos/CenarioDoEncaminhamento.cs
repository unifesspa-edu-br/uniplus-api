namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os recursos de um processo, com o edital que o teste põe em vigor, o prazo de cada recurso e, nos recursos contra o resultado de
/// uma chamada, a convocação e a versão dela.
/// </summary>
internal sealed class CenarioDoEncaminhamento
{
    private readonly Dictionary<Guid, PrazoDaDecisaoRecorrida> _prazoDasDecisoes = [];
    private readonly IPrazoDeRecursoRepository _prazos = Substitute.For<IPrazoDeRecursoRepository>();
    private readonly EncaminhamentoDosRecursos _encaminhamento;

    internal CenarioDoEncaminhamento()
    {
        _prazos.ObterPrazosDasDecisoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_prazoDasDecisoes);
        Encerradas();
        Composicoes.ObterDaBancaAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => ComposicaoCompleta(chamada.ArgAt<Guid>(0)));
        Julgamentos.ContarSemDecisaoPorBancaAsync(default, default!, default)
            .ReturnsForAnyArgs(new Dictionary<Guid, int>());
        Avaliacoes.ListarDasInscricoesAsync(default!, default!, default).ReturnsForAnyArgs(Array.Empty<AvaliacaoNaAnalise>());
        Avaliacoes.ListarQuemAvaliouAsync(default!, default).ReturnsForAnyArgs(Array.Empty<(Guid Id, PessoaDaBanca Pessoa)>()
            .ToLookup(static item => item.Id, static item => item.Pessoa));
        Agenda.ListarFaltasVigentesAsync(default!, default).ReturnsForAnyArgs(Array.Empty<FaltaVigente>());
        _encaminhamento = new(
            Julgamentos, new DestinoForaDeChamada(_prazos, new ConfiguracaoVigenteDoProcesso(Processos, new EnvelopeCodec())),
            new DistribuicaoDoRecursoDeChamada(new BancasDoRecursoDaChamada(Convocacoes, new ConfiguracaoVigenteDoProcesso(Processos, LeitorDaChamada)), Formas, Aptidao),
            new CadastroDaBancaSobTrava(null!, Composicoes, Cadastros), Relogio, Logger);
    }

    internal IComposicaoDaBancaRepository Composicoes { get; } = Substitute.For<IComposicaoDaBancaRepository>();

    internal IAvaliacoesDaConvocacaoRepository Avaliacoes { get; } = Substitute.For<IAvaliacoesDaConvocacaoRepository>();

    internal IAgendaDasBancasRepository Agenda { get; } = Substitute.For<IAgendaDasBancasRepository>();

    internal IResultadosDasAvaliacoesRepository Resultados { get; } = Substitute.For<IResultadosDasAvaliacoesRepository>();

    internal AptidaoDasBancasDoRecurso Aptidao => new(Composicoes, Cadastros,
        new QuemAvaliouAPessoa(Avaliacoes, Resultados, Convocacoes, Agenda), Julgamentos, Relogio);

    private static ComposicaoDaBanca ComposicaoCompleta(Guid id)
    {
        BancaDeTeste banca = new(id);
        banca.Titular("presidencia", FuncaoNaBanca.Presidencia);
        banca.Titular("vice", FuncaoNaBanca.VicePresidencia);
        banca.Titular("integrante");
        return banca.Composicao;
    }

    internal IFormaDeEncaminhamentoRepository Formas { get; } = Substitute.For<IFormaDeEncaminhamentoRepository>();

    internal void Modo(FormaEmVigor modo) =>
        Formas.ObterEmVigorAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(chamada => chamada.ArgAt<IReadOnlyCollection<Guid>>(1).ToDictionary(static id => id, _ => modo));

    internal void ModoAutomatico() => Modo(new(FormaDeEncaminhamento.Automatica, 1));

    internal ICadastroDaBancaRepository Cadastros { get; } = Substitute.For<ICadastroDaBancaRepository>();

    /// <summary>As bancas que a unidade encerrou; sem nenhuma informada, todas estão abertas.</summary>
    internal void Encerradas(params Guid[] bancas) =>
        Cadastros.ListarEncerradasAsync(default, default!, default).ReturnsForAnyArgs(bancas.ToHashSet());

    internal FakeTimeProvider Relogio { get; } = new(RecursoContraAClassificacaoDoPsr.Fim);

    internal IJulgamentosDeRecurso Julgamentos { get; } = Substitute.For<IJulgamentosDeRecurso>();

    internal IPrazoDeRecursoRepository Prazos => _prazos;

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IConvocacaoReader Convocacoes { get; } = Substitute.For<IConvocacaoReader>();

    /// <summary>Lê as versões das convocações, que o teste monta.</summary>
    internal IRegistroCodecsEnvelope LeitorDaChamada { get; } = Substitute.For<IRegistroCodecsEnvelope>();

    internal IUnitOfWork UnidadeDeTrabalho { get; } = Substitute.For<IUnitOfWork>();

    internal LoggerCapturadoDeTeste<EncaminhamentoDosRecursos> Logger { get; } = new();

    internal EncaminhamentoDosRecursos Encaminhamento => _encaminhamento;

    internal JulgamentoDeRecurso Aberto() => JulgamentoDeRecurso.Abrir(
        Guid.CreateVersion7(), Guid.CreateVersion7(), RecursoContraAClassificacaoDoPsr.DecisaoDaClassificacao, Relogio.GetUtcNow());

    /// <summary>Um julgamento aberto que a leitura do banco devolve como o último da decisão.</summary>
    internal JulgamentoDeRecurso AbertoNoBanco()
    {
        JulgamentoDeRecurso julgamento = Aberto();
        Julgamentos.ObterUltimoSemResultadoAsync(
            julgamento.ProcessoSeletivoId, julgamento.InscricaoId, julgamento.Contestada, Arg.Any<CancellationToken>()).Returns(julgamento);
        return julgamento;
    }

    /// <summary>Reúne ao julgamento um recurso do prazo que termina em <paramref name="fim"/>, aberto pela versão informada.</summary>
    internal void Recorrer(JulgamentoDeRecurso julgamento, DateTimeOffset fim, Guid versaoDoPrazo) =>
        julgamento.Receber(NoPrazo(julgamento, fim, versaoDoPrazo));

    internal void Recorrer(JulgamentoDeRecurso julgamento, DateTimeOffset inicio, DateTimeOffset fim, Guid versaoDoPrazo)
    {
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(julgamento);
        _prazoDasDecisoes[recorrida.Id] = new(inicio, fim, versaoDoPrazo);
        julgamento.Receber(recorrida);
    }

    /// <summary>A decisão recorrida em um recurso daquele prazo, ainda fora do julgamento.</summary>
    internal DecisaoContestadaNoRecurso NoPrazo(JulgamentoDeRecurso julgamento, DateTimeOffset fim, Guid versaoDoPrazo)
    {
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(julgamento);
        _prazoDasDecisoes[recorrida.Id] = new(fim, fim, versaoDoPrazo);
        return recorrida;
    }

    /// <summary>Põe o edital em vigor no processo do julgamento, no instante atual do cenário.</summary>
    internal VersaoConfiguracao Vigora(JulgamentoDeRecurso julgamento, byte[] edital)
    {
        VersaoConfiguracao versao = RecursoContraAClassificacaoDoPsr.Edital(julgamento.ProcessoSeletivoId, edital);
        Processos.ObterVersaoVigenteAsync(julgamento.ProcessoSeletivoId, Relogio.GetUtcNow(), Arg.Any<CancellationToken>()).Returns(versao);
        return versao;
    }

    internal async Task EncaminharAsync(params JulgamentoDeRecurso[] julgamentos)
    {
        IReadOnlyList<RecursoEmEspera> esperas = await _encaminhamento.EncaminharAsync(julgamentos[0].ProcessoSeletivoId, julgamentos, CancellationToken.None);
        _encaminhamento.RegistrarEsperas(esperas);
    }

    /// <summary>Entrega ao consumidor a mensagem do recurso que contesta as decisões informadas.</summary>
    internal Task ConsumirAsync(Guid processoId, params DecisaoContestadaNoRecurso[] semJulgamento)
    {
        Guid recursoId = Guid.CreateVersion7();
        Julgamentos.ListarDecisoesSemJulgamentoAsync(processoId, recursoId, Arg.Any<CancellationToken>()).Returns(semJulgamento);
        return RecursoApresentadoHandler.Handle(
            new RecursoApresentadoEvent(processoId, recursoId, Relogio.GetUtcNow()), Processos, new AberturaDoJulgamento(Julgamentos, Relogio),
            _encaminhamento, UnidadeDeTrabalho, CancellationToken.None);
    }
}
