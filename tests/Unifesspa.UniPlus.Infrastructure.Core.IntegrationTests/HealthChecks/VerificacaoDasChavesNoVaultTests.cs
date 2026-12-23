namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(VaultContainerFixture.CollectionName)]
public sealed class VerificacaoDasChavesNoVaultTests(VaultContainerFixture vault)
{
    [Fact]
    public async Task Verificar_TodasAsChavesPresentesComAPoliticaDaApi_Saudavel()
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault);
        string token = await vault.CriarTokenComPoliticaAsync(cenario.PoliticaSoDeUso);
        await using ServiceProvider provedor = cenario.CriarProvedor(token);

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Healthy, resultado.Description);
    }

    [Theory]
    [InlineData(CenarioDasChavesDoVault.ChaveDeCifra, "cifrar e decifrar")]
    [InlineData(CenarioDasChavesDoVault.ChaveDeHmac, "calcular HMAC")]
    public async Task Verificar_UmaChaveAusente_DegradadoSoComONomeDela(string ausente, string uso)
    {
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, ausente);
        string token = await vault.CriarTokenComPoliticaAsync(cenario.PoliticaSoDeUso);
        await using ServiceProvider provedor = cenario.CriarProvedor(token);

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Degraded);
        resultado.Description.Should().Contain($"{ausente} ({uso}): ").And.NotContain(";");
    }

    [Fact]
    public async Task Verificar_SemPermissaoDeDecifrarComUmaChave_DegradadoComONomeDela()
    {
        const string semPermissao = CenarioDasChavesDoVault.ChaveDeCifra;
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault);
        string token = await vault.CriarTokenComPoliticaAsync(
            $$"""
            {{cenario.PoliticaSoDeUso}}
            path "{{cenario.Transit}}/decrypt/{{semPermissao}}" { capabilities = ["deny"] }
            """);
        await using ServiceProvider provedor = cenario.CriarProvedor(token);

        HealthReportEntry resultado = await provedor.VerificarAsync();

        resultado.Status.Should().Be(HealthStatus.Degraded);
        resultado.Description.Should().Be(
            $"Chaves do Vault que não responderam: {semPermissao} (cifrar e decifrar): ausente ou sem permissão.");
    }

    [Fact]
    public async Task Verificar_ChaveCriadaDepoisDaFalha_VoltaASaudavelPassadoOIntervaloSemReiniciar()
    {
        const string ausente = CenarioDasChavesDoVault.ChaveDeCifra;
        using CenarioDasChavesDoVault cenario = await CenarioDasChavesDoVault.CriarAsync(vault, ausente);
        RelogioControlado relogio = new();
        DateTimeOffset inicio = DateTimeOffset.UtcNow;
        relogio.ParaNo(inicio);
        await using ServiceProvider provedor = cenario.CriarProvedor(relogio: relogio);

        (await provedor.VerificarAsync()).Status.Should().Be(HealthStatus.Degraded);
        await cenario.CriarChaveAsync(ausente);
        (await provedor.VerificarAsync()).Status.Should().Be(HealthStatus.Degraded, "o resultado anterior ainda é reaproveitado");
        relogio.ParaNo(inicio.AddSeconds(60));

        (await provedor.VerificarAsync()).Status.Should().Be(HealthStatus.Healthy);
    }
}
