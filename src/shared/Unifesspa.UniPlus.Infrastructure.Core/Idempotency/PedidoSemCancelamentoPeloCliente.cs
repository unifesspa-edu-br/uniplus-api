namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

using Microsoft.AspNetCore.Http;

/// <summary>
/// Permite concluir o pedido aceito mesmo após a desconexão, limitando sua duração ao prazo do servidor.
/// </summary>
internal sealed class PedidoSemCancelamentoPeloCliente : IDisposable
{
    private readonly HttpContext _http;
    private readonly CancellationTokenSource _prazo;

    public PedidoSemCancelamentoPeloCliente(HttpContext http, TimeSpan duracao, TimeProvider tempo)
    {
        _http = http;
        Original = http.RequestAborted;
        _prazo = new CancellationTokenSource(duracao, tempo);
        http.RequestAborted = _prazo.Token;
    }

    public CancellationToken Original { get; }

    public void Dispose()
    {
        _http.RequestAborted = Original;
        _prazo.Dispose();
    }
}
