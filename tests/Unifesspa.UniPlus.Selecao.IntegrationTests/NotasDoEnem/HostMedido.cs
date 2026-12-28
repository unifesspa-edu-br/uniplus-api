namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using JasperFx.CodeGeneration;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Wolverine;

/// <summary>O host em que o cálculo pode ser gravado, com o cronômetro ligado ao contexto e à leitura do último cálculo.</summary>
internal sealed class HostMedido : IAsyncDisposable
{
    private HostMedido(WebApplicationFactory<HostAssemblyMarker> host, CronometroDoCalculo cronometro)
    {
        Host = host;
        Cronometro = cronometro;
    }

    internal WebApplicationFactory<HostAssemblyMarker> Host { get; }

    internal CronometroDoCalculo Cronometro { get; }

    internal static HostMedido Criar(CascadingFixture fixture)
    {
        CronometroDoCalculo cronometro = new();
        WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste
            .Criar(fixture, umaOpcao: true, ajustar: ConfiguracaoComCalculoDeTeste.ComCorteNaRedacao)
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos => Instrumentar(servicos, cronometro)));
        return new(host, cronometro);
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        Cronometro.Dispose();
    }

    private static void Instrumentar(IServiceCollection servicos, CronometroDoCalculo cronometro)
    {
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<ILeitorDoUltimoCalculoDaClassificacao>(provedor =>
            new CronometroDoCalculo.Leitor(new LeitorDoUltimoCalculoDaClassificacao(provedor.GetRequiredService<UniPlusDbContext>()), cronometro)));
        // O código gerado cria o leitor original; a medição exige gerar o código de novo.
        servicos.ConfigureWolverine(static opcoes => opcoes.CodeGeneration.TypeLoadMode = TypeLoadMode.Dynamic);
        servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(cronometro.Interceptadores));
    }
}
