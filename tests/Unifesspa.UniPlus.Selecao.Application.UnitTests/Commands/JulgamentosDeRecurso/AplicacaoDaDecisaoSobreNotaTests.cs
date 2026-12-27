namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.JulgamentosDeRecurso;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Events.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class AplicacaoDaDecisaoSobreNotaTests
{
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
