namespace Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Permite adiar efeitos até a confirmação do pedido.</summary>
public interface IConfirmacaoDoPedido
{
    void GravarMesmoNaRecusa();
    void AposConfirmar(Func<CancellationToken, Task> acao);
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
