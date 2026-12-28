namespace Unifesspa.UniPlus.Host.IntegrationTests;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// A lista que a API verifica em uso. Os nomes ficam por extenso porque cada um precisa existir no Vault de cada ambiente:
/// chave nova ou renomeada muda também a infraestrutura.
/// </summary>
[Collection(MonolitoHostCollection.Name)]
public sealed class ChavesDoVaultVerificadasNoHostTests(MonolitoPostgresFixture fixture)
{
    private static readonly ChaveDoVault[] ChavesDaApi =
    [
        new("uniplus-idempotency-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-email-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-selecao-identificadores-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-selecao-sensiveis-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-selecao-contatos-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-configuracao-identificadores-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-configuracao-contatos-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-discentes-identificadores-aesgcm", UsoDaChaveDoVault.CifrarEDecifrar),
        new("uniplus-selecao-identificadores-hmac", UsoDaChaveDoVault.CalcularHmac),
        new("uniplus-selecao-sensiveis-hmac", UsoDaChaveDoVault.CalcularHmac),
        new("uniplus-selecao-confirmacao-hmac", UsoDaChaveDoVault.CalcularHmac),
        new("uniplus-configuracao-identificadores-hmac", UsoDaChaveDoVault.CalcularHmac),
        new("instalacao-codigo", UsoDaChaveDoVault.CalcularHmac),
    ];

    [Fact(DisplayName = "A API verifica todas as chaves que usa no Vault, cada uma com o seu uso")]
    public async Task ChavesVerificadas_SaoTodasAsQueAApiUsa() =>
        (await LerChavesVerificadasAsync()).Should().BeEquivalentTo(ChavesDaApi);

    [Fact(DisplayName = "A chave do cursor trocada por configuração também é verificada")]
    public async Task ChavesVerificadas_ChaveDoCursorConfigurada_EntraNaLista()
    {
        IReadOnlyList<ChaveDoVault> chaves = await LerChavesVerificadasAsync(("UniPlus:Pagination:Cursor:KeyName", "chave-propria-do-cursor"));

        chaves.Should().BeEquivalentTo([.. ChavesDaApi, new ChaveDoVault("chave-propria-do-cursor", UsoDaChaveDoVault.CifrarEDecifrar)]);
    }

    /// <summary>O Program lê o provedor de cifra antes de montar o host, e só <c>UseSetting</c> chega a tempo dessa leitura.</summary>
    private async Task<IReadOnlyList<ChaveDoVault>> LerChavesVerificadasAsync(params (string Nome, string Valor)[] configuracoes)
    {
        await using MonolitoApiFactory fabrica = new(fixture.ConnectionString, wolverineEnabled: false);
        await using WebApplicationFactory<HostAssemblyMarker> host = fabrica.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("UniPlus:Encryption:Provider", "vault");
            builder.UseSetting("UniPlus:Encryption:VaultAddress", "http://127.0.0.1:1");
            builder.UseSetting("UniPlus:Encryption:VaultToken", "token-de-teste");
            foreach ((string nome, string valor) in configuracoes)
            {
                builder.UseSetting(nome, valor);
            }
        });

        return host.Services.GetRequiredService<VerificacaoDasChavesDoVault>().Chaves;
    }
}
