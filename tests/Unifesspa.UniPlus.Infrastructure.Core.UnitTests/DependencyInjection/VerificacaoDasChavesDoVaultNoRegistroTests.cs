namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.DependencyInjection;

using System.Reflection;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Infrastructure.Core.HealthChecks;
using Unifesspa.UniPlus.Infrastructure.Core.Pagination;

public sealed class VerificacaoDasChavesDoVaultNoRegistroTests
{
    private static readonly Assembly Executavel = typeof(VerificacaoDasChavesDoVaultNoRegistroTests).Assembly;

    [Theory]
    [InlineData("local")]
    [InlineData(null)]
    public void AddVerificacaoDasChavesDoVault_CifraLocal_NaoRegistraAVerificacao(string? provedorDeCifra)
    {
        using ServiceProvider provedor = CriarProvedor(provedorDeCifra);

        Registros(provedor).Should().BeEmpty();
        provedor.GetService<VerificacaoDasChavesDoVault>().Should().BeNull();
    }

    [Theory]
    [InlineData("vault")]
    [InlineData("VAULT")]
    public void AddVerificacaoDasChavesDoVault_CifraNoVault_RegistraComoDegradadaForaDaProntidao(string provedorDeCifra)
    {
        using ServiceProvider provedor = CriarProvedor(provedorDeCifra);

        HealthCheckRegistration registro = Registros(provedor).Should().ContainSingle().Subject;
        registro.Name.Should().Be("chaves-do-vault");
        registro.FailureStatus.Should().Be(HealthStatus.Degraded);
        registro.Tags.Should().BeEmpty();
        registro.Timeout.Should().Be(TimeSpan.FromSeconds(3));
        registro.Factory(provedor).Should().BeOfType<ChavesDoVaultHealthCheck>();
    }

    [Fact]
    public void AddVerificacaoDasChavesDoVault_ChaveDoCursorConfigurada_EntraNaListaVerificada()
    {
        using ServiceProvider provedor = CriarProvedor("vault", "chave-propria-do-cursor");

        provedor.GetRequiredService<VerificacaoDasChavesDoVault>().Chaves
            .Should().Contain(new ChaveDoVault("chave-propria-do-cursor", UsoDaChaveDoVault.CifrarEDecifrar));
    }

    [Fact]
    public void AddVerificacaoDasChavesDoVault_ChaveDoCursorIgualAOutraDeclarada_EntraUmaVez()
    {
        using ServiceProvider provedor = CriarProvedor("vault");

        provedor.GetRequiredService<VerificacaoDasChavesDoVault>().Chaves.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AddVerificacaoDasChavesDoVault_CifraNoVault_CriaAConsultaDasChaves()
    {
        using ServiceProvider provedor = CriarProvedor("vault");

        provedor.GetRequiredService<ConsultaDasChavesNoVault>().Should().NotBeNull();
    }

    [Fact]
    public async Task AddVerificacaoDasChavesDoVault_JwtDoServiceAccountAusente_FicaDegradadaSemExcecao()
    {
        string caminhoSemArquivo = Path.Join(Path.GetTempPath(), Path.GetRandomFileName());
        await using ServiceProvider provedor = CriarProvedorAjustado("vault", new()
        {
            ["UniPlus:Encryption:VaultToken"] = null,
            ["UniPlus:Encryption:KubernetesRole"] = "papel-de-teste",
            ["UniPlus:Encryption:KubernetesJwtPath"] = caminhoSemArquivo,
        });

        HealthReport relatorio = await provedor.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        HealthReportEntry entrada = relatorio.Entries["chaves-do-vault"];
        entrada.Status.Should().Be(HealthStatus.Degraded);
        entrada.Exception.Should().BeNull();
        entrada.Description.Should().Contain("credencial de acesso ao Vault não lida").And.NotContain(caminhoSemArquivo);
    }

    [Fact]
    public void AddVerificacaoDasChavesDoVault_ArgumentoNulo_Recusa()
    {
        IConfiguration configuracao = new ConfigurationBuilder().Build();
        IServiceCollection servicos = new ServiceCollection();

        FluentActions.Invoking(() => HealthChecksServiceCollectionExtensions.AddVerificacaoDasChavesDoVault(null!, configuracao, Executavel))
            .Should().Throw<ArgumentNullException>().WithParameterName("services");
        FluentActions.Invoking(() => servicos.AddVerificacaoDasChavesDoVault(null!, Executavel))
            .Should().Throw<ArgumentNullException>().WithParameterName("configuration");
        FluentActions.Invoking(() => servicos.AddVerificacaoDasChavesDoVault(configuracao, null!))
            .Should().Throw<ArgumentNullException>().WithParameterName("executavel");
    }

    private static ICollection<HealthCheckRegistration> Registros(ServiceProvider provedor) =>
        provedor.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

    private static ServiceProvider CriarProvedor(string? provedorDeCifra, string chaveDoCursor = CursorPaginationOptions.DefaultKeyName) =>
        CriarProvedorAjustado(provedorDeCifra, new() { ["UniPlus:Pagination:Cursor:KeyName"] = chaveDoCursor });

    private static ServiceProvider CriarProvedorAjustado(string? provedorDeCifra, Dictionary<string, string?> ajustes)
    {
        IConfiguration configuracao = new ConfigurationBuilder()
            .AddInMemoryCollection(ValoresDaConfiguracao(provedorDeCifra, ajustes)).Build();
        return new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System)
            .AddUniPlusEncryption(configuracao).AddCursorPagination(configuracao)
            .AddVerificacaoDasChavesDoVault(configuracao, Executavel).BuildServiceProvider();
    }

    private static Dictionary<string, string?> ValoresDaConfiguracao(string? provedorDeCifra, Dictionary<string, string?> ajustes)
    {
        Dictionary<string, string?> valores = new()
        {
            ["UniPlus:Encryption:Provider"] = provedorDeCifra,
            ["UniPlus:Encryption:VaultAddress"] = "http://vault.vault.svc:8200",
            ["UniPlus:Encryption:VaultToken"] = "token-de-teste",
        };
        foreach ((string chave, string? valor) in ajustes)
        {
            valores[chave] = valor;
        }

        return valores;
    }
}
