namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.HealthChecks;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Infrastructure.Seguranca;
using Unifesspa.UniPlus.Infrastructure.Core.Email;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

/// <summary>
/// As chaves da API num Transit engine próprio de cada teste, para que a chave ausente de um não dependa das chaves que
/// outro criou no mesmo Vault.
/// </summary>
internal sealed class CenarioDasChavesDoVault : IDisposable
{
    internal const string ChaveDeCifra = PedidoDeEmail.NomeDaChaveDeCifra;
    internal const string ChaveDeHmac = ResumoDeCodigoDeConfirmacao.NomeDaChave;

    private readonly HttpClient _administracao;

    private CenarioDasChavesDoVault(VaultContainerFixture vault)
    {
        Endereco = vault.VaultAddress;
        _administracao = vault.CreateAdminClient();
    }

    internal string Endereco { get; }

    internal string Transit { get; } = $"transit-{Guid.NewGuid():N}";

    /// <summary>Permite usar todas as chaves e não permite criar nenhuma, como a política da API.</summary>
    internal string PoliticaSoDeUso => string.Join('\n', new[] { "encrypt", "decrypt", "hmac" }
        .Select(operacao => $$"""path "{{Transit}}/{{operacao}}/*" { capabilities = ["update"] }"""));

    /// <summary>Permite também criar a chave ausente ao cifrar.</summary>
    internal string PoliticaQueCriaChaves => $$"""path "{{Transit}}/*" { capabilities = ["create", "update"] }""";

    internal static async Task<CenarioDasChavesDoVault> CriarAsync(VaultContainerFixture vault, params string[] ausentes)
    {
        CenarioDasChavesDoVault cenario = new(vault);
        using HttpResponseMessage resposta = await cenario._administracao
            .PostAsJsonAsync($"/v1/sys/mounts/{cenario.Transit}", new { type = "transit" });
        resposta.EnsureSuccessStatusCode();
        string[] verificadas = await cenario.LerNomesDasChavesVerificadasAsync();
        // Uma chave que a verificação não consulta não prova nada por estar ausente.
        ausentes.Except(verificadas, StringComparer.Ordinal).Should().BeEmpty();
        await Task.WhenAll(verificadas.Except(ausentes, StringComparer.Ordinal).Select(cenario.CriarChaveAsync));
        return cenario;
    }

    internal async Task CriarChaveAsync(string nome)
    {
        using HttpResponseMessage resposta = await _administracao
            .PostAsJsonAsync($"/v1/{Transit}/keys/{nome}", new { type = "aes256-gcm96" });
        resposta.EnsureSuccessStatusCode();
    }

    internal async Task<(HttpStatusCode Estado, string DadosDaChave)> LerChaveAsync(string nome)
    {
        using HttpResponseMessage resposta = await _administracao.GetAsync(new Uri($"/v1/{Transit}/keys/{nome}", UriKind.Relative));
        JsonElement corpo = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        return (resposta.StatusCode, corpo.TryGetProperty("data", out JsonElement dados) ? dados.GetRawText() : "");
    }

    public void Dispose() => _administracao.Dispose();

    // A lista que a própria verificação consulta, montada como a API a registra.
    private async Task<string[]> LerNomesDasChavesVerificadasAsync()
    {
        await using ServiceProvider provedor = this.CriarProvedor();
        return [.. provedor.GetRequiredService<VerificacaoDasChavesDoVault>().Chaves.Select(static chave => chave.Nome)];
    }
}
