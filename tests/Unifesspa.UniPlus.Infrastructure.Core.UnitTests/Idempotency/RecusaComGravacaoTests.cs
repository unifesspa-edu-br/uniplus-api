namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Idempotency;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;

public sealed class RecusaComGravacaoTests
{
    [Fact]
    public void GravarMesmoNaRecusa_PedidosAninhados_SinalizaSomenteOAtivo()
    {
        IConfirmacaoDoPedido primeiro = Substitute.For<IConfirmacaoDoPedido>();
        IConfirmacaoDoPedido segundo = Substitute.For<IConfirmacaoDoPedido>();
        AmbienteDoPedido.GravarMesmoNaRecusa();
        using (AmbienteDoPedido.Ativar(primeiro))
        using (AmbienteDoPedido.Ativar(segundo))
            AmbienteDoPedido.GravarMesmoNaRecusa();
        primeiro.DidNotReceive().GravarMesmoNaRecusa();
        segundo.Received(1).GravarMesmoNaRecusa();
    }
}
