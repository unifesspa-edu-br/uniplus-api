namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Cryptography;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authentication;

/// <summary>
/// Os serviços de cifra e de índice registrados como na aplicação, com login Kubernetes num
/// <see cref="VaultSimulado"/>.
/// </summary>
internal sealed class CifraLigadaAoVaultSimulado : IAsyncDisposable
{
    public const string Jwt = "jwt-de-teste.sem-valor.real";

    /// <summary>O maior tempo limite que as opções aceitam, para o cliente não desistir de uma operação retida.</summary>
    public static readonly TimeSpan MaiorTempoLimiteAceito = TimeSpan.FromSeconds(30);

    private readonly string _arquivoDoJwt = Path.Join(Path.GetTempPath(), $"uniplus-jwt-{Guid.NewGuid():N}");
    private readonly ServiceProvider _provedor;

    private readonly string? _tokenFixo;
    private readonly TimeSpan? _tempoLimite;

    /// <param name="tokenFixo">Autentica pelo token informado; sem ele, por login Kubernetes.</param>
    /// <param name="tempoLimite">Tempo limite de cada chamada ao Vault; sem ele, vale o padrão das opções.</param>
    public CifraLigadaAoVaultSimulado(string? tokenFixo = null, TimeSpan? tempoLimite = null)
    {
        _tokenFixo = tokenFixo;
        _tempoLimite = tempoLimite;
        DevolverJwt();
        ServiceCollection servicos = new();
        servicos.AddLogging(registro => registro.SetMinimumLevel(LogLevel.Trace).AddProvider(Registro));
        servicos.AddUniPlusEncryption(new ConfigurationBuilder().AddInMemoryCollection(Configuracao()).Build());
        _provedor = servicos.BuildServiceProvider();
    }

    public VaultSimulado Vault { get; } = new();

    public ColetorDeRegistros Registro { get; } = new();

    public Task<byte[]> OperarAsync(ServicoDoVault servico) => servico == ServicoDoVault.Cifra
        ? _provedor.GetRequiredService<IUniPlusEncryptionService>().EncryptAsync("chave-de-teste", [1, 2, 3])
        : _provedor.GetRequiredService<IUniPlusBlindIndexService>().ComputarAsync("chave-de-indice", new byte[] { 1 });

    /// <summary>A consulta das chaves, com a mesma credencial dos serviços e o próprio cliente.</summary>
    public ConsultaDasChavesNoVault CriarConsultaDasChaves() =>
        new(_provedor.GetRequiredService<IOptions<EncryptionOptions>>(), TimeSpan.FromSeconds(30));

    public void DevolverJwt() => File.WriteAllText(_arquivoDoJwt, Jwt);

    public void ApagarJwt() => File.Delete(_arquivoDoJwt);

    public async ValueTask DisposeAsync()
    {
        await _provedor.DisposeAsync();
        Vault.Dispose();
        ApagarJwt();
    }

    private Dictionary<string, string?> Configuracao()
    {
        Dictionary<string, string?> valores = new()
        {
            ["UniPlus:Encryption:Provider"] = "vault",
            ["UniPlus:Encryption:VaultAddress"] = Vault.Endereco,
            ["UniPlus:Encryption:KubernetesRole"] = _tokenFixo is null ? "papel-de-teste" : null,
            ["UniPlus:Encryption:VaultToken"] = _tokenFixo,
            ["UniPlus:Encryption:KubernetesJwtPath"] = _arquivoDoJwt,
        };
        if (_tempoLimite is { } tempoLimite)
        {
            valores["UniPlus:Encryption:TempoLimiteDaChamadaAoVault"] = tempoLimite.ToString("c");
        }

        return valores;
    }
}
