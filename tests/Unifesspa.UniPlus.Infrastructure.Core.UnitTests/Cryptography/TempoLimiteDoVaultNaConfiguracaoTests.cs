namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

/// <summary>
/// O tempo limite de cada chamada ao Vault entra pela configuração da seção UniPlus:Encryption:
/// padrão de dez segundos, valor dentro do intervalo aceito na subida e valor fora recusado no boot.
/// </summary>
public sealed class TempoLimiteDoVaultNaConfiguracaoTests
{
    private static readonly string ChaveBase64Valida = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void SemConfiguracao_TempoLimitePadraoDeDezSegundos()
    {
        EncryptionOptions opcoes = new();

        opcoes.TempoLimiteDaChamadaAoVault.Should().Be(TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData("00:00:00")]
    [InlineData("-00:00:01")]
    [InlineData("00:00:31")]
    [InlineData("1.00:00:00")]
    [InlineData("10")]
    public void ValorForaDoIntervalo_RecusaASubida(string valor)
    {
        IStartupValidator startupValidator = CriarProvedorVault(valor).GetRequiredService<IStartupValidator>();

        Action ato = () => startupValidator.Validate();

        ato.Should().Throw<OptionsValidationException>().WithMessage("*TempoLimiteDaChamadaAoVault*00:00:10*");
    }

    [Fact]
    public void MaximoDeTrintaSegundos_AceitoNaSubida()
    {
        IStartupValidator startupValidator = CriarProvedorVault("00:00:30").GetRequiredService<IStartupValidator>();

        Action ato = () => startupValidator.Validate();

        ato.Should().NotThrow();
    }

    [Fact]
    public void ProviderLocal_IgnoraOTempoLimiteInvalido()
    {
        IStartupValidator startupValidator = CriarProvedorLocal("00:00:00").GetRequiredService<IStartupValidator>();

        Action ato = () => startupValidator.Validate();

        ato.Should().NotThrow();
    }

    private static ServiceProvider CriarProvedorVault(string tempoLimite)
    {
        Dictionary<string, string?> valores = new()
        {
            ["UniPlus:Encryption:Provider"] = "vault",
            ["UniPlus:Encryption:VaultAddress"] = "http://vault.vault.svc:8200",
            ["UniPlus:Encryption:KubernetesRole"] = "uniplus-api",
            ["UniPlus:Encryption:TempoLimiteDaChamadaAoVault"] = tempoLimite,
        };
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        return new ServiceCollection().AddLogging().AddUniPlusEncryption(configuracao).BuildServiceProvider();
    }

    private static ServiceProvider CriarProvedorLocal(string tempoLimite)
    {
        Dictionary<string, string?> valores = new()
        {
            ["UniPlus:Encryption:Provider"] = "local",
            ["UniPlus:Encryption:LocalKey"] = ChaveBase64Valida,
            ["UniPlus:Encryption:TempoLimiteDaChamadaAoVault"] = tempoLimite,
        };
        IConfiguration configuracao = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        return new ServiceCollection().AddLogging().AddUniPlusEncryption(configuracao).BuildServiceProvider();
    }
}
