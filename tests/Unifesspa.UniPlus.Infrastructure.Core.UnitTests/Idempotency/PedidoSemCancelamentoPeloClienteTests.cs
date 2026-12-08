namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

public sealed class PedidoSemCancelamentoPeloClienteTests
{
    [Fact(DisplayName = "O prazo do servidor independe da conexão e restaura o cancelamento original")]
    public void Pedido_ConexaoCancelada_UsaPrazoDoServidor()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource conexao = new();
        DefaultHttpContext http = new() { RequestAborted = conexao.Token };
        using (new PedidoSemCancelamentoPeloCliente(http, TimeSpan.FromMinutes(5), tempo))
        {
            conexao.Cancel();
            http.RequestAborted.IsCancellationRequested.Should().BeFalse();
            tempo.Advance(TimeSpan.FromMinutes(5));
            http.RequestAborted.IsCancellationRequested.Should().BeTrue();
        }

        http.RequestAborted.Should().Be(conexao.Token);
    }
}
