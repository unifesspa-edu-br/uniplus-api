namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

/// <summary>O maior conjunto de páginas em memória do processo, amostrado a cada 50 ms enquanto uma etapa roda.</summary>
internal sealed class AmostraDeMemoria : IDisposable
{
    private readonly PeriodicTimer _intervalo = new(TimeSpan.FromMilliseconds(50));
    private readonly Task<long> _maior;

    public AmostraDeMemoria() => _maior = AmostrarAsync();

    /// <summary>Encerra a amostragem e devolve o maior valor visto, em bytes.</summary>
    internal Task<long> EncerrarAsync()
    {
        _intervalo.Dispose();
        return _maior;
    }

    public void Dispose() => _intervalo.Dispose();

    private async Task<long> AmostrarAsync()
    {
        long maior = Environment.WorkingSet;
        while (await _intervalo.WaitForNextTickAsync())
            maior = Math.Max(maior, Environment.WorkingSet);
        return Math.Max(maior, Environment.WorkingSet);
    }
}
