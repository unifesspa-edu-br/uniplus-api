namespace Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Permite adiar efeitos até a confirmação ou o desfazimento do pedido.</summary>
public interface IConfirmacaoDoPedido
{
    void GravarMesmoNaRecusa();
    void AposConfirmar(Func<CancellationToken, Task> acao);

    /// <summary>
    /// Adia a ação para depois de desfazer o pedido recusado, quando nenhuma trava está presa, e antes da resposta. A falha da ação
    /// substitui a resposta da recusa.
    /// </summary>
    void AposDesfazer(Func<CancellationToken, Task> acao);
}

/// <summary>Compartilha a confirmação do pedido entre os módulos.</summary>
public static class AmbienteDoPedido
{
    private static readonly AsyncLocal<IConfirmacaoDoPedido?> Ambiente = new();

    public static IConfirmacaoDoPedido? Atual => Ambiente.Value;

    public static IDisposable Ativar(IConfirmacaoDoPedido? pedido)
    {
        IConfirmacaoDoPedido? anterior = Ambiente.Value;
        Ambiente.Value = pedido;
        return new Restauracao(anterior);
    }

    public static void GravarMesmoNaRecusa() => Atual?.GravarMesmoNaRecusa();

    public static IDisposable Suspender() => Ativar(null);

    public static Task AposConfirmarAsync(Func<CancellationToken, Task> acao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acao);
        if (Atual is not { } pedido) return acao(cancellationToken);
        pedido.AposConfirmar(acao);
        return Task.CompletedTask;
    }

    /// <summary>Sem pedido ativo, não há o que desfazer: a ação roda na hora.</summary>
    public static Task AposDesfazerAsync(Func<CancellationToken, Task> acao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(acao);
        if (Atual is not { } pedido) return acao(cancellationToken);
        pedido.AposDesfazer(acao);
        return Task.CompletedTask;
    }

    private sealed class Restauracao(IConfirmacaoDoPedido? anterior) : IDisposable
    {
        private bool _descartado;
        public void Dispose()
        {
            if (_descartado) return;
            Ambiente.Value = anterior;
            _descartado = true;
        }
    }
}
