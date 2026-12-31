namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

public sealed class EnvioAoGoogleTests
{
    [Fact]
    public async Task EnviarAsync_TokenDemoraMaisQueOPrazo_NaoEnviaPedido()
    {
        TaskCompletionSource<Result<string>> token = new(TaskCreationOptions.RunContinuationsAsynchronously);
        AcessoControlado acesso = new(_ => token.Task);
        IHttpClientFactory clientes = Substitute.For<IHttpClientFactory>();
        using HttpRequestMessage pedido = new(HttpMethod.Get, "https://example.org/");
        EnvioAoGoogle envio = new(clientes, acesso, NullLogger.Instance, "teste", "escopo");
        string resultado = await envio.EnviarAsync(pedido, "consultar", _ => "acesso", "temporaria", (_, _) => Task.FromResult("ok"), CancellationToken.None);
        token.SetResult(Result<string>.Success("token"));
        Assert.Equal("temporaria", resultado);
        clientes.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    [Fact]
    public async Task EnviarAsync_CancelamentoDeQuemChamou_PropagaCancelamento()
    {
        AcessoControlado acesso = new(async cancelado =>
        {
            await Task.Delay(Timeout.Infinite, cancelado);
            return Result<string>.Success("token");
        });
        IHttpClientFactory clientes = Substitute.For<IHttpClientFactory>();
        using CancellationTokenSource cancelamento = new();
        using HttpRequestMessage pedido = new(HttpMethod.Get, "https://example.org/");
        EnvioAoGoogle envio = new(clientes, acesso, NullLogger.Instance, "teste", "escopo");
        Task<string> tarefa = envio.EnviarAsync(pedido, "consultar", _ => "acesso", "temporaria", (_, _) => Task.FromResult("ok"), cancelamento.Token);
        await cancelamento.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tarefa);
        clientes.DidNotReceive().CreateClient(Arg.Any<string>());
    }

    private sealed class AcessoControlado(Func<CancellationToken, Task<Result<string>>> obter) : IAcessoAoGoogle
    {
        public Task<Result<string>> ObterTokenDeAcessoAsync(IReadOnlyCollection<string> escopos, CancellationToken cancellationToken) =>
            obter(cancellationToken);
    }
}
