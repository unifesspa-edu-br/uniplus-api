namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.HealthChecks;

using AwesomeAssertions;

using Microsoft.Extensions.Diagnostics.HealthChecks;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;

public sealed class ChavesDoVaultHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_TodasAsChavesResponderam_Saudavel()
    {
        HealthCheckResult resultado = await VerificarAsync(static _ => null);

        resultado.Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task CheckHealthAsync_ChavesQueFalharam_DegradadoComNomeUsoEMotivoDeCadaUma()
    {
        HealthCheckResult resultado = await VerificarAsync(static chave => chave.Nome switch
        {
            "b-hmac" => "falha HTTP 503",
            "a-cifra" => "ausente ou sem permissão",
            _ => null,
        });

        resultado.Status.Should().Be(HealthStatus.Degraded);
        resultado.Description.Should().Be(
            "Chaves do Vault que não responderam: a-cifra (cifrar e decifrar): ausente ou sem permissão; "
            + "b-hmac (calcular HMAC): falha HTTP 503.");
        resultado.Exception.Should().BeNull();
    }

    private static Task<HealthCheckResult> VerificarAsync(Func<ChaveDoVault, string?> consultar)
    {
        ChaveDoVault[] chaves =
        [
            new("c-cifra", UsoDaChaveDoVault.CifrarEDecifrar),
            new("b-hmac", UsoDaChaveDoVault.CalcularHmac),
            new("a-cifra", UsoDaChaveDoVault.CifrarEDecifrar),
        ];
        VerificacaoDasChavesDoVault verificacao = new(chaves, chave => Task.FromResult(consultar(chave)), TimeProvider.System);

        return new ChavesDoVaultHealthCheck(verificacao).CheckHealthAsync(new HealthCheckContext());
    }
}
