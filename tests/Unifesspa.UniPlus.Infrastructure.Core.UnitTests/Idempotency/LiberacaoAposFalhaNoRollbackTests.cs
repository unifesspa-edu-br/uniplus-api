namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Filters;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class LiberacaoAposFalhaNoRollbackTests
{
    [Fact(DisplayName = "Falha ao desfazer libera a reserva e propaga a falha original")]
    public async Task ExecutarNaTransacaoAsync_OperacaoERollbackFalham_LiberaEPropagaFalhaOriginal()
    {
        IIdempotencyStore store = Substitute.For<IIdempotencyStore>();
        IdempotentExecution execucao = ApoioDaExecucaoIdempotente.CriarExecucao(store);
        InvalidOperationException falha = new("falha na operação");
        PosseDaReserva posse = CriarPosseComFalhaNoRollback();
        ReservaDeIdempotencia reserva = new(Guid.NewGuid(), new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

        store.PrenderAsync(reserva.Id, Arg.Any<CancellationToken>()).Returns(true);
        ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(CancellationToken.None);
        await using ResponseCapture captura = new(contexto.HttpContext.Response);
        Func<Task> executar = () => execucao.ExecutarNaTransacaoAsync(contexto, () => Task.FromException<ResourceExecutedContext>(falha), reserva, posse, captura);

        (await executar.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(falha);
        await store.Received(1).DeleteAsync(reserva.Id, CancellationToken.None);
    }

    private static PosseDaReserva CriarPosseComFalhaNoRollback()
    {
        InvalidOperationException falhaNoRollback = new("falha ao desfazer");
        DbTransaction transacao = Substitute.For<DbTransaction>();
        transacao.RollbackAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(falhaNoRollback));
        return ApoioDaExecucaoIdempotente.CriarPosse(transacao);
    }
}
