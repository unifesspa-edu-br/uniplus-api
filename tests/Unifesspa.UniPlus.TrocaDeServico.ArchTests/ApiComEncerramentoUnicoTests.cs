namespace Unifesspa.UniPlus.TrocaDeServico.ArchTests;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

public sealed class ApiComEncerramentoUnicoTests
{
    [Fact(DisplayName = "Duas paradas ao mesmo tempo param a API uma vez, e a segunda espera a primeira")]
    public async Task StopAsync_DuasVezes_ParaUmaVez()
    {
        using ApiFalsa api = new();
        ApiComEncerramentoUnico unica = new(api);

        Task primeira = unica.StopAsync();
        Task segunda = unica.StopAsync();

        Assert.False(segunda.IsCompleted);
        api.FimDaParada.SetResult();
        await Task.WhenAll(primeira, segunda);
        Assert.Equal(1, api.Paradas);
    }

    [Fact(DisplayName = "A falha da parada chega a todos os que pediram a parada")]
    public async Task StopAsync_ComFalha_LancaParaTodos()
    {
        using ApiFalsa api = new();
        ApiComEncerramentoUnico unica = new(api);
        Task primeira = unica.StopAsync();
        Task segunda = unica.StopAsync();

        api.FimDaParada.SetException(new InvalidOperationException("falha na parada"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => primeira);
        await Assert.ThrowsAsync<InvalidOperationException>(() => segunda);
        await Assert.ThrowsAsync<InvalidOperationException>(() => unica.StopAsync());
    }

    [Fact(DisplayName = "Vários descartes, assíncronos e síncrono, descartam a API uma vez, e quem chega depois espera")]
    public async Task Descartar_VariasVezes_DescartaUmaVez()
    {
        using ApiFalsa api = new();
        ApiComEncerramentoUnico unica = new(api);

        Task primeiro = unica.DisposeAsync().AsTask();
        Task segundo = unica.DisposeAsync().AsTask();

        Assert.False(segundo.IsCompleted);
        api.FimDoDescarte.SetResult();
        await Task.WhenAll(primeiro, segundo);
        unica.Dispose();
        Assert.Equal(1, api.Descartes);
    }

    [Fact(DisplayName = "A falha do descarte chega a todos os que pediram o descarte")]
    public async Task DisposeAsync_ComFalha_LancaParaTodos()
    {
        using ApiFalsa api = new();
        ApiComEncerramentoUnico unica = new(api);
        Task primeiro = unica.DisposeAsync().AsTask();
        Task segundo = unica.DisposeAsync().AsTask();

        api.FimDoDescarte.SetException(new InvalidOperationException("falha no descarte"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => primeiro);
        await Assert.ThrowsAsync<InvalidOperationException>(() => segundo);
    }

    [Fact(DisplayName = "O descarte termina quando o contêiner de serviços também é dono da API", Timeout = 30_000)]
    public async Task DisposeAsync_ComContainerDono_Termina()
    {
        using ApiFalsa api = new();
        api.FimDoDescarte.SetResult();
        ServiceCollection servicos = new();
        servicos.AddSingleton<IHost>(_ => new ApiComEncerramentoUnico(api));
        ServiceProvider container = servicos.BuildServiceProvider();
        api.Container = container;

        await ((IAsyncDisposable)container.GetRequiredService<IHost>()).DisposeAsync();

        Assert.Equal(1, api.Descartes);
        Assert.Throws<ObjectDisposedException>(() => container.GetRequiredService<IHost>());
    }

    private sealed class ApiFalsa : IHost, IAsyncDisposable
    {
        private int _paradas;
        private int _descartes;

        public TaskCompletionSource FimDaParada { get; } = new();

        public TaskCompletionSource FimDoDescarte { get; } = new();

        public ServiceProvider? Container { get; set; }

        public int Paradas => _paradas;

        public int Descartes => _descartes;

        public IServiceProvider Services => Container ?? throw new InvalidOperationException("Sem contêiner neste teste.");

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _paradas);
            return FimDaParada.Task;
        }

        public async ValueTask DisposeAsync()
        {
            Interlocked.Increment(ref _descartes);
            await FimDoDescarte.Task;
            if (Container is not null) await Container.DisposeAsync();
        }

        public void Dispose()
        {
            // O dono do descarte nos testes é ApiComEncerramentoUnico, pelo caminho assíncrono.
        }
    }
}
