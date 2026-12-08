namespace Unifesspa.UniPlus.Portal.UnitTests.Origens;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed class CancelamentoDasOrigensTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Consulta_OrigemAguardandoCancelamento_PropagaTokenDoChamador(bool contrato)
    {
        using OrigemAguardando origem = new();
        using ServiceProvider provedor = OrigensMontagem.Montar(origem);
        using IServiceScope escopo = provedor.CreateScope();
        using CancellationTokenSource cancelamento = new();
        Task consulta = Consultar(escopo.ServiceProvider, contrato, cancelamento.Token);
        await origem.Iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await cancelamento.CancelAsync();
        Func<Task> chamada = () => consulta.WaitAsync(TimeSpan.FromSeconds(5));
        OperationCanceledException excecao = (await chamada.Should().ThrowAsync<OperationCanceledException>()).Which;
        excecao.CancellationToken.Should().Be(cancelamento.Token);
    }

    private static Task Consultar(IServiceProvider servicos, bool contrato, CancellationToken token) => contrato
        ? servicos.GetRequiredService<IContratoPublicoDoCertame>().ObterPorIdentificadorAsync("certame", token)
        : servicos.GetRequiredService<IRegistroDeAtosDoCertame>().LerAtosAsync(Guid.Parse("0192a000-0000-7000-8000-000000000001"), token);

    private sealed class OrigemAguardando : HttpMessageHandler
    {
        public TaskCompletionSource Iniciada { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Iniciada.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException();
        }
    }
}
