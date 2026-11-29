namespace Unifesspa.UniPlus.TrocaDeServico.ArchTests;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

public sealed class ServicosDeTesteExtensionsTests
{
    [Fact]
    public void RemoverServicoHospedadoDeTeste_ServicoComum_RecusaSemRemover()
    {
        IServiceCollection servicos = new ServiceCollection();
        ServiceDescriptor original = ServiceDescriptor.Scoped<IDisposable, MemoryStream>();
        servicos.AdicionarServicoDeTeste(original);

        Assert.Throws<InvalidOperationException>(() => servicos.RemoverServicoHospedadoDeTeste(original));
        Assert.Contains(original, servicos);
        Assert.Throws<InvalidOperationException>(() => servicos.AdicionarServicoDeTeste(original));
    }

    [Fact]
    public void RemoverServicoHospedadoDeTeste_RegistroHospedado_PreservaOsDemaisERecusaAcrescimoComum()
    {
        IServiceCollection servicos = new ServiceCollection();
        ServiceDescriptor primeiro = ServiceDescriptor.Singleton<IHostedService, PrimeiroHospedado>();
        ServiceDescriptor segundo = ServiceDescriptor.Singleton<IHostedService, SegundoHospedado>();
        servicos.AcrescentarAoConjuntoDeRegistros(primeiro);
        servicos.AcrescentarAoConjuntoDeRegistros(segundo);

        servicos.RemoverServicoHospedadoDeTeste(primeiro);

        Assert.DoesNotContain(primeiro, servicos);
        Assert.Contains(segundo, servicos);
        Assert.Throws<InvalidOperationException>(() => servicos.AdicionarServicoDeTeste(primeiro));
    }

    private sealed class PrimeiroHospedado : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class SegundoHospedado : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
