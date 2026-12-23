namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Hosting;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Middleware;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

public sealed class EncerramentoDaApiDeTesteTests(InfraCoreApiFactory fabrica) : IClassFixture<InfraCoreApiFactory>
{
    private const int Repeticoes = 4;

    [Fact(DisplayName = "Cada API de teste descartada para os seus serviços uma única vez")]
    public async Task Descartar_VariasApis_ParaCadaUmaUmaVez()
    {
        ServicoQueContaParadas[] servicos = [.. Enumerable.Range(0, Repeticoes).Select(static _ => new ServicoQueContaParadas())];

        for (int i = 0; i < Repeticoes; i++)
        {
            await DescartarAsync(IniciarCom(fabrica, servicos[i]), sincrono: i % 2 == 0);
        }

        servicos.Select(static s => s.Paradas).Should().AllBeEquivalentTo(1);
    }

    [Fact(DisplayName = "A falha de um serviço ao parar chega a quem descarta a API de teste")]
    public async Task Descartar_ServicoFalhaAoParar_LancaAFalha()
    {
        ServicoQueContaParadas servico = new() { Falha = new InvalidOperationException("falha ao parar") };

        // Fábrica própria: ela descarta também as derivadas, e a compartilhada repetiria a falha no fim da classe.
        InfraCoreApiFactory propria = new();
        IniciarCom(propria, servico);

        Func<Task> descartar = () => DescartarAsync(propria, sincrono: false);

        await descartar.Should().ThrowAsync<InvalidOperationException>().WithMessage("falha ao parar");
    }

    private static WebApplicationFactory<HostAssemblyMarker> IniciarCom(InfraCoreApiFactory origem, ServicoQueContaParadas servico)
    {
        WebApplicationFactory<HostAssemblyMarker> derivada = origem.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            servicos => servicos.AcrescentarAoConjuntoDeRegistros(ServiceDescriptor.Singleton<IHostedService>(servico))));
        derivada.StartServer();
        return derivada;
    }

    private static async Task DescartarAsync(WebApplicationFactory<HostAssemblyMarker> api, bool sincrono)
    {
        if (sincrono)
        {
            await Task.Run(api.Dispose);
            return;
        }

        await api.DisposeAsync();
    }

    private sealed class ServicoQueContaParadas : IHostedService
    {
        private int _paradas;

        public int Paradas => Volatile.Read(ref _paradas);

        public Exception? Falha { get; init; }

        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _paradas);
            return Falha is null ? Task.CompletedTask : Task.FromException(Falha);
        }
    }
}
