namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.Extensions.Hosting;

/// <summary>Para e descarta a API de teste uma única vez, mesmo que o teste e o <c>Program</c> peçam ao mesmo tempo.</summary>
/// <remarks>
/// No teste, o <c>Program</c> também percebe o início da parada e encerra a mesma API, o que não ocorre em produção. Quem pede
/// depois espera a operação já iniciada e recebe o mesmo resultado, inclusive a exceção.
/// </remarks>
public sealed class ApiComEncerramentoUnico(IHost api) : IHost, IAsyncDisposable
{
    private readonly AsyncLocal<bool> _descartandoNesteFluxo = new();
    private TaskCompletionSource? _parada;
    private TaskCompletionSource? _descarte;

    public IServiceProvider Services => api.Services;

    public Task StartAsync(CancellationToken cancellationToken = default) => api.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken = default) =>
        TentarIniciar(ref _parada, out TaskCompletionSource parada)
            ? ConcluirAsync(parada, () => api.StopAsync(cancellationToken))
            : parada.Task.WaitAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        // O contêiner de serviços é dono desta API e a descarta de novo, de dentro do próprio descarte: esperar seria não terminar.
        if (_descartandoNesteFluxo.Value)
        {
            return;
        }

        await (TentarIniciar(ref _descarte, out TaskCompletionSource descarte)
            ? ConcluirAsync(descarte, DescartarAsync)
            : descarte.Task).ConfigureAwait(false);
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private async Task DescartarAsync()
    {
        _descartandoNesteFluxo.Value = true;
        if (api is IAsyncDisposable descartavel)
        {
            await descartavel.DisposeAsync().ConfigureAwait(false);
            return;
        }

        api.Dispose();
    }

    private static bool TentarIniciar(ref TaskCompletionSource? guardada, out TaskCompletionSource operacao)
    {
        TaskCompletionSource nova = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource? anterior = Interlocked.CompareExchange(ref guardada, nova, null);
        operacao = anterior ?? nova;
        return anterior is null;
    }

    private static async Task ConcluirAsync(TaskCompletionSource operacao, Func<Task> executar)
    {
        try
        {
            await executar().ConfigureAwait(false);
            operacao.SetResult();
        }
        catch (Exception ex)
        {
            operacao.SetException(ex);
            throw;
        }
    }
}
