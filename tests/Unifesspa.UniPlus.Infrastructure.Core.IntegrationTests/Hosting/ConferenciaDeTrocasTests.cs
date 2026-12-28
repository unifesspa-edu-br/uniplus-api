namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Hosting;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Middleware;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine;

public sealed class ConferenciaDeTrocasTests
{
    [Fact]
    public void ConferirTrocas_MarcacaoSomenteDoTesteEmAuto_RecusaTroca()
    {
        using InfraCoreApiFactory origem = new();
        using WebApplicationFactory<HostAssemblyMarker> api = CriarApi(origem, typeof(IObrigatoriedadeLegalRepository), TypeLoadMode.Auto);

        InvalidOperationException erro = Assert.Throws<InvalidOperationException>(() => api.StartServer());

        Assert.Contains(nameof(IObrigatoriedadeLegalRepository), erro.Message, StringComparison.Ordinal);
        Assert.Contains("TypeLoadMode.Dynamic", erro.Message, StringComparison.Ordinal);
        Assert.Contains("na API", erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConferirTrocas_MarcacaoEmConfigureServicesDaFabricaDerivadaEmAuto_RecusaTroca()
    {
        using InfraCoreApiFactory origem = new();
        using WebApplicationFactory<HostAssemblyMarker> api = origem.WithWebHostBuilder(builder => builder.ConfigureServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IObrigatoriedadeLegalRepository>(_ => throw new InvalidOperationException()));
            servicos.ConfigureWolverine(opcoes => opcoes.CodeGeneration.AlwaysUseServiceLocationFor<IObrigatoriedadeLegalRepository>());
        }));

        InvalidOperationException erro = Assert.Throws<InvalidOperationException>(() => api.StartServer());
        Assert.Contains(nameof(IObrigatoriedadeLegalRepository), erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ConferirTrocas_MarcacaoSomenteDoTesteEmDynamic_AceitaTroca()
    {
        using InfraCoreApiFactory origem = new();
        using WebApplicationFactory<HostAssemblyMarker> api = CriarApi(origem, typeof(IObrigatoriedadeLegalRepository), TypeLoadMode.Dynamic);

        api.StartServer();
    }

    [Fact]
    public void ConferirTrocas_MarcacaoDaApiEmAuto_AceitaTroca()
    {
        using InfraCoreApiFactory origem = new();
        using WebApplicationFactory<HostAssemblyMarker> api = CriarApi(origem, typeof(IUnitOfWork), TypeLoadMode.Auto);

        api.StartServer();
    }

    private static WebApplicationFactory<HostAssemblyMarker> CriarApi(InfraCoreApiFactory origem, Type tipo, TypeLoadMode modo) =>
        origem.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped(tipo, _ => throw new InvalidOperationException("Substituto de teste.")));
            servicos.ConfigureWolverine(opcoes =>
            {
                opcoes.CodeGeneration.TypeLoadMode = modo;
                if (tipo == typeof(IObrigatoriedadeLegalRepository))
                {
                    opcoes.CodeGeneration.AlwaysUseServiceLocationFor(tipo);
                }
            });
        }));
}
