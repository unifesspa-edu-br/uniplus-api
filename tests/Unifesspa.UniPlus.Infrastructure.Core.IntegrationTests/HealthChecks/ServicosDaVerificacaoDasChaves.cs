namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>Registra a verificação das chaves como a API registra, contra o Vault informado.</summary>
internal static class ServicosDaVerificacaoDasChaves
{
    internal static IServiceCollection AdicionarVerificacaoDasChaves(
        this IServiceCollection servicos, string endereco, string transit, string token, TimeProvider relogio)
    {
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UniPlus:Encryption:Provider"] = "vault",
            ["UniPlus:Encryption:VaultAddress"] = endereco,
            ["UniPlus:Encryption:VaultToken"] = token,
            ["UniPlus:Encryption:VaultTransitMount"] = transit,
        }).Build();

        return servicos.AddLogging().AdicionarServicoDeTeste(ServiceDescriptor.Singleton(relogio))
            .AddUniPlusEncryption(configuracao)
            .AddVerificacaoDasChavesDoVault(configuracao, typeof(HostAssemblyMarker).Assembly);
    }

    internal static ServiceProvider CriarProvedor(
        this CenarioDasChavesDoVault cenario, string token = VaultContainerFixture.RootToken, TimeProvider? relogio = null) =>
        CriarProvedor(cenario.Endereco, cenario.Transit, token, relogio);

    internal static ServiceProvider CriarProvedor(
        string endereco, string transit = "transit", string token = VaultContainerFixture.RootToken, TimeProvider? relogio = null) =>
        new ServiceCollection().AdicionarVerificacaoDasChaves(endereco, transit, token, relogio ?? TimeProvider.System)
            .BuildServiceProvider();

    internal static async Task<HealthReportEntry> VerificarAsync(this ServiceProvider provedor)
    {
        HealthReport relatorio = await provedor.GetRequiredService<HealthCheckService>().CheckHealthAsync();
        return relatorio.Entries["chaves-do-vault"];
    }
}
