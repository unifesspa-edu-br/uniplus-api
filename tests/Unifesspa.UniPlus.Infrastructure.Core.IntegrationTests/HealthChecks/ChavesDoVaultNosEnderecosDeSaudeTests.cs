namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;

using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(VaultContainerFixture.CollectionName)]
public sealed class ChavesDoVaultNosEnderecosDeSaudeTests(VaultContainerFixture vault)
{
    private const string Ausente = CenarioDasChavesDoVault.ChaveDeCifra;

    [Theory]
    [InlineData("/health/ready")]
    [InlineData("/health/live")]
    public async Task Consultar_ChaveAusente_ProntidaoEAtividadeContinuamRespondendo200(string caminho)
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, Ausente);

        (HttpStatusCode estado, string corpo) = await ConsultarAsync(cenario, caminho);

        estado.Should().Be(HttpStatusCode.OK);
        corpo.Should().Be("Healthy");
    }

    [Fact]
    public async Task Consultar_ChaveAusente_RelatorioCompletoTrazSoNomeDaVerificacaoEEstado()
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, Ausente);

        (HttpStatusCode estado, string corpo) = await ConsultarAsync(cenario, "/health");

        estado.Should().Be(HttpStatusCode.OK);
        corpo.Should().Be("""{"status":"Degraded","verificacoes":{"chaves-do-vault":{"status":"Degraded"}}}""");
    }

    private static async Task<(HttpStatusCode Estado, string Corpo)> ConsultarAsync(CenarioDasChavesDoVault cenario, string caminho)
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AdicionarVerificacaoDasChaves(
            cenario.Endereco, cenario.Transit, VaultContainerFixture.RootToken, TimeProvider.System);
        await using WebApplication servidor = builder.Build();
        servidor.MapUniPlusHealthChecks();
        await servidor.StartAsync();

        using HttpClient cliente = servidor.GetTestClient();
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri(caminho, UriKind.Relative));
        return (resposta.StatusCode, await resposta.Content.ReadAsStringAsync());
    }
}
