namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// O Vault cria a chave ausente quando alguém cifra com ela e o token pode criar. A verificação usa a chave sem deixar que
/// isso aconteça.
/// </summary>
[Collection(VaultContainerFixture.CollectionName)]
public sealed class VerificacaoNaoCriaChaveNoVaultTests(VaultContainerFixture vault)
{
    [Fact]
    public async Task Verificar_ChaveExistente_CifraEDecifraSemAlterarAChave()
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault);
        (HttpStatusCode Estado, string DadosDaChave) antes = await cenario.LerChaveAsync(CenarioDasChavesDoVault.ChaveDeCifra);
        await using ServiceProvider provedor = cenario.CriarProvedor();

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Healthy, resultado.Description);
        antes.Estado.Should().Be(HttpStatusCode.OK);
        (await cenario.LerChaveAsync(CenarioDasChavesDoVault.ChaveDeCifra)).Should().Be(antes);
    }

    [Theory]
    [InlineData(CenarioDasChavesDoVault.ChaveDeCifra)]
    [InlineData(CenarioDasChavesDoVault.ChaveDeHmac)]
    public async Task Verificar_ChaveAusenteETokenQuePodeCriar_AcusaEContinuaAusente(string ausente)
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, ausente);
        string token = await vault.CriarTokenComPoliticaAsync(cenario.PoliticaQueCriaChaves);

        await ConferirQueContinuaAusenteAsync(cenario, token, ausente);
    }

    [Theory]
    [InlineData(CenarioDasChavesDoVault.ChaveDeCifra)]
    [InlineData(CenarioDasChavesDoVault.ChaveDeHmac)]
    public async Task Verificar_ChaveAusenteETokenDeRaiz_AcusaEContinuaAusente(string ausente)
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, ausente);

        await ConferirQueContinuaAusenteAsync(cenario, VaultContainerFixture.RootToken, ausente);
    }

    private static async Task ConferirQueContinuaAusenteAsync(CenarioDasChavesDoVault cenario, string token, string ausente)
    {
        await using ServiceProvider provedor = cenario.CriarProvedor(token);

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Degraded);
        resultado.Description.Should().Contain(ausente).And.EndWith("não encontrada.").And.NotContain(";");
        (await cenario.LerChaveAsync(ausente)).Estado.Should().Be(HttpStatusCode.NotFound);
    }
}
