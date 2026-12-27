namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public sealed class AplicacaoDaDecisaoSobreNotaTests
{
    [Fact]
    public void EsperaPelaAplicacaoAutomatica_Repeticoes_TemPrazoMaiorQueASoma()
    {
        TimeSpan soma = TimeSpan.FromTicks(PrazosDaAplicacaoDaNota.Repeticoes.Sum(static prazo => prazo.Ticks));
        PrazosDaAplicacaoDaNota.EsperaPelaAplicacaoAutomatica.Should().BeGreaterThan(soma);
    }

    [Fact]
    public async Task ConferirAsync_DecisaoDesfavoravel_NaoTravaNemGravaNemLeContexto()
    {
        CenarioDaBancaQueJulga cenario = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(cenario, SentidoDoMotivo.Desfavoravel);
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        Guid processo = cenario.Julgamento.ProcessoSeletivoId;
        Guid julgamento = cenario.Julgamento.Id;
        Guid decisao = cenario.Julgamento.Decisao!.Id;
        repositorio.ObterJulgamentoAsync(processo, julgamento, default).Returns(cenario.Julgamento);
        cenario.Processos.ClearReceivedCalls();
        (await new AplicacaoDaDecisaoSobreNota(cenario.Processos, repositorio, Leitura(cenario)).ConferirAsync(processo, julgamento, decisao, default)).Should().BeNull();
        await NaoAlterouAsync(cenario.Processos, repositorio);
    }

    private static async Task NaoAlterouAsync(IProcessoSeletivoRepository processos, INotasDaDecisaoDeRecurso repositorio)
    {
        await processos.DidNotReceiveWithAnyArgs().TravarSemImpedirLinhasFilhasAsync(default, default);
        await processos.DidNotReceiveWithAnyArgs().ObterVersaoVigenteAsync(default, default, default);
        await repositorio.DidNotReceiveWithAnyArgs().JaProcessadaAsync(default, default);
        repositorio.DidNotReceive().Adicionar(Arg.Any<NotasDaDecisaoDeRecurso>(), Arg.Any<DecisaoComNotaProcessada>());
    }

    [Fact]
    public async Task Handle_ContextoAusente_PropagaFalhaTecnicaSemSalvar()
    {
        CenarioDaBancaQueJulga cenario = new();
        await EventoDaDecisaoSobreNotaTests.PrepararDecisaoAsync(cenario, SentidoDoMotivo.Favoravel);
        INotasDaDecisaoDeRecurso repositorio = Substitute.For<INotasDaDecisaoDeRecurso>();
        DecisaoDeRecursoSobreNotaEvent evento = new(cenario.Julgamento.ProcessoSeletivoId, cenario.Julgamento.Id,
            cenario.Julgamento.Decisao!.Id, cenario.Julgamento.Decisao.DecididaEm);
        repositorio.ObterJulgamentoAsync(evento.ProcessoSeletivoId, evento.JulgamentoId, default).Returns(cenario.Julgamento);
        cenario.Processos.ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new KeyNotFoundException());
        cenario.UnidadeDeTrabalho.ClearReceivedCalls();
        Func<Task> executar = () => DecisaoDeRecursoSobreNotaHandler.Handle(evento, new(cenario.Processos, repositorio, Leitura(cenario)), cenario.UnidadeDeTrabalho, default);
        (await executar.Should().ThrowAsync<FalhaTecnicaNaAplicacaoDaNotaException>()).Which.InnerException.Should().BeOfType<KeyNotFoundException>();
        await cenario.UnidadeDeTrabalho.DidNotReceive().SalvarAlteracoesAsync(default);
    }

    private static LeituraDoContextoDasNotas Leitura(CenarioDaBancaQueJulga cenario) =>
        new(new(cenario.Processos, Substitute.For<IRegistroCodecsEnvelope>()), Substitute.For<IInscritosDaEdicaoDoEnem>(),
            Substitute.For<ILeitorDaEvidenciaDoRetornoDoInep>(), new(Substitute.For<IAvaliacoesDaEtapaReader>(),
                Substitute.For<ILeitorDosConflitosDoRetornoDoInep>()));
}
