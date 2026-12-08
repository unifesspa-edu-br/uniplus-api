namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class ExecucaoComPrazoEsgotadoTests
{
    [Fact(DisplayName = "O prazo do servidor esgotado antes da cifra impede a cifragem")]
    public async Task CifrarAsync_PrazoEsgotado_RecusaOperacao()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource prazo = new(TimeSpan.FromMinutes(5), tempo);
        ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(prazo.Token);
        IIdempotencyStore store = Substitute.For<IIdempotencyStore>();
        IdempotentExecution execucao = ApoioDaExecucaoIdempotente.CriarExecucao(store, tempo: tempo);
        ResponseCapture captura = new(contexto.HttpContext.Response);
        await using (captura.ConfigureAwait(false))
        {
            tempo.Advance(TimeSpan.FromMinutes(5));
            Func<Task> executar = () => execucao.CifrarAsync(contexto.HttpContext, captura);
            await executar.Should().ThrowAsync<OperationCanceledException>();
        }
        await store.DidNotReceiveWithAnyArgs().CompleteAsync(default, default, default, default!, default, default);
    }

    [Fact(DisplayName = "A cifra que não termina esgota o prazo e não guarda a resposta")]
    public async Task CifrarAsync_CifraNaoTermina_EsgotaPrazo()
    {
        FakeTimeProvider tempo = new();
        ResourceExecutingContext contexto = ApoioDaExecucaoIdempotente.CriarContexto(CancellationToken.None);
        IIdempotencyStore store = Substitute.For<IIdempotencyStore>();
        IUniPlusEncryptionService cifra = CriarCifraPendente();
        IdempotentExecution execucao = ApoioDaExecucaoIdempotente.CriarExecucao(store, cifra, tempo);
        ResponseCapture captura = new(contexto.HttpContext.Response);
        await using (captura.ConfigureAwait(false))
        {
            Task executar = execucao.CifrarAsync(contexto.HttpContext, captura);
            tempo.Advance(TimeSpan.FromSeconds(10));
            await executar.Invoking(static tarefa => tarefa).Should().ThrowAsync<TimeoutException>();
        }
        await store.DidNotReceiveWithAnyArgs().CompleteAsync(default, default, default, default!, default, default);
    }

    private static IUniPlusEncryptionService CriarCifraPendente()
    {
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        TaskCompletionSource<byte[]> pendente = new(TaskCreationOptions.RunContinuationsAsynchronously);
        cifra.EncryptAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(pendente.Task);
        return cifra;
    }
}
