namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>Cada decisão contestada sem julgamento vai para o julgamento que ainda a recebe, ou abre um.</summary>
public sealed class AberturaDoJulgamentoTests
{
    private static readonly Guid RecursoId = Guid.CreateVersion7();
    private static readonly DecisaoContestada Classificacao = DaFase(TipoMotivoDeDecisao.Classificacao);

    private readonly IJulgamentosDeRecurso _julgamentos = Substitute.For<IJulgamentosDeRecurso>();
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2027, 1, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly List<JulgamentoDeRecurso> _abertos = [];

    public AberturaDoJulgamentoTests() =>
        _julgamentos.AdicionarAsync(Arg.Do<JulgamentoDeRecurso>(_abertos.Add), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

    [Fact(DisplayName = "Cada decisão que nunca teve julgamento abre o seu, no instante da abertura")]
    public async Task DecisoesSemJulgamento_AbremUmParaCada()
    {
        (Guid processo, Guid inscricao) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        DecisaoContestada homologacao = DaFase(TipoMotivoDeDecisao.HomologacaoDasInscricoes);
        DecisaoContestadaNoRecurso[] recorridas =
            [DecisaoRecorridaDeTeste.De(processo, inscricao, Classificacao), DecisaoRecorridaDeTeste.De(processo, inscricao, homologacao)];

        await AbrirAsync(processo, recorridas);

        _abertos.Select(static julgamento => julgamento.Contestada).Should().Equal(Classificacao, homologacao);
        _abertos.SelectMany(static julgamento => julgamento.Recursos).Select(static recurso => recurso.DecisaoRecorridaId)
            .Should().Equal(recorridas.Select(static recorrida => recorrida.Id));
        _abertos.Should().OnlyContain(julgamento => julgamento.ProcessoSeletivoId == processo && julgamento.InscricaoId == inscricao
            && julgamento.AnteriorId == null && julgamento.AbertoEm == _relogio.GetUtcNow());
    }

    [Fact(DisplayName = "O julgamento em curso recebe a decisão recorrida, e nenhum outro é aberto")]
    public async Task JulgamentoEmCurso_RecebeADecisao()
    {
        JulgamentoDeRecurso emCurso = JulgamentoDeRecurso.Abrir(Guid.CreateVersion7(), Guid.CreateVersion7(), Classificacao, _relogio.GetUtcNow());
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(emCurso);
        UltimoJulgamento(emCurso);

        await AbrirAsync(emCurso.ProcessoSeletivoId, recorrida);

        emCurso.Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(recorrida.Id);
        await _julgamentos.Received(1).PrepararGravacaoAsync(emCurso, Arg.Any<CancellationToken>());
        _abertos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Depois da decisão, o recurso novo abre o julgamento seguinte, e o decidido não muda")]
    public async Task JulgamentoDecidido_AbreOSeguinte()
    {
        JulgamentoDeRecurso decidido = JulgamentoDecididoDeTeste.Da(Classificacao);
        DecisaoContestadaNoRecurso recorrida = DecisaoRecorridaDeTeste.Do(decidido);
        UltimoJulgamento(decidido);

        await AbrirAsync(decidido.ProcessoSeletivoId, recorrida);

        JulgamentoDeRecurso seguinte = _abertos.Should().ContainSingle().Subject;
        (seguinte.AnteriorId, seguinte.Contestada).Should().Be((decidido.Id, Classificacao));
        seguinte.Recursos.Should().ContainSingle().Which.DecisaoRecorridaId.Should().Be(recorrida.Id);
        decidido.Recursos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem decisão pendente, nada é aberto")]
    public async Task SemDecisaoPendente_NadaAbre()
    {
        await AbrirAsync(Guid.CreateVersion7());

        _abertos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A mensagem do recurso trava o processo em modo compartilhado antes de ler, e grava no fim")]
    public async Task Mensagem_TravaAntesDeLerEGravaNoFim()
    {
        IProcessoSeletivoRepository processos = Substitute.For<IProcessoSeletivoRepository>();
        IUnitOfWork unidadeDeTrabalho = Substitute.For<IUnitOfWork>();
        Guid processo = Guid.CreateVersion7();
        _julgamentos.ListarDecisoesSemJulgamentoAsync(processo, RecursoId, Arg.Any<CancellationToken>()).Returns([]);

        await RecursoApresentadoHandler.Handle(
            new RecursoApresentadoEvent(processo, RecursoId, _relogio.GetUtcNow()), processos, Abertura(), unidadeDeTrabalho, CancellationToken.None);

        Received.InOrder(() =>
        {
            _ = processos.TravarParaLeituraAsync(processo, Arg.Any<CancellationToken>());
            _ = _julgamentos.ListarDecisoesSemJulgamentoAsync(processo, RecursoId, Arg.Any<CancellationToken>());
            _ = unidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        });
    }

    private Task AbrirAsync(Guid processo, params DecisaoContestadaNoRecurso[] semJulgamento)
    {
        _julgamentos.ListarDecisoesSemJulgamentoAsync(processo, RecursoId, Arg.Any<CancellationToken>()).Returns(semJulgamento);
        return Abertura().AbrirAsync(processo, RecursoId, CancellationToken.None);
    }

    private AberturaDoJulgamento Abertura() => new(_julgamentos, _relogio);

    private void UltimoJulgamento(JulgamentoDeRecurso ultimo) => _julgamentos
        .ObterUltimoSemResultadoAsync(ultimo.ProcessoSeletivoId, ultimo.InscricaoId, ultimo.Contestada, Arg.Any<CancellationToken>()).Returns(ultimo);

    private static DecisaoContestada DaFase(TipoMotivoDeDecisao tipo) =>
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), tipo, alvo: null, chamadaId: null);
}
