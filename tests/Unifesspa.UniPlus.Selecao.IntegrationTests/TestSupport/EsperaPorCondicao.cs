namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

internal static class EsperaPorCondicao
{
    internal static async Task AguardarAsync(Func<CancellationToken, Task<bool>> condicao, CancellationToken prazo, int intervaloEmMilissegundos = 50)
    {
        while (!await condicao(prazo))
            await Task.Delay(TimeSpan.FromMilliseconds(intervaloEmMilissegundos), prazo);
    }

    internal static async Task AguardarAsync(Func<CancellationToken, Task<bool>> condicao, TimeSpan limite, Func<Task<string>> mensagem)
    {
        using CancellationTokenSource prazo = new(limite);
        try
        {
            await AguardarAsync(condicao, prazo.Token);
        }
        catch (OperationCanceledException cancelamento) when (prazo.IsCancellationRequested)
        {
            throw new TimeoutException(await mensagem(), cancelamento);
        }
    }
}
