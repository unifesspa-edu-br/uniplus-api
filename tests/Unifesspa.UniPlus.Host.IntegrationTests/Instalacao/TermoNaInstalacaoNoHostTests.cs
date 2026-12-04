namespace Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Host.IntegrationTests.Pedidos;

/// <summary>
/// A instalação não depende da publicação do termo e não registra exceção nas trilhas.
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class TermoNaInstalacaoNoHostTests : InstalacaoTestBase, IAsyncLifetime
{
    public TermoNaInstalacaoNoHostTests(MonolitoDaInstalacaoFixture fixture)
        : base(fixture)
    {
    }

    public Task InitializeAsync() => ResetarAsync();

    public Task DisposeAsync() => ResetarAsync();

    [Fact(DisplayName = "A instalação sem termo publicado não registra exceção nas trilhas")]
    public async Task SemTermo_NaoRegistraExcecao()
    {
        Guid id = await ConfirmarAsync();

        (await TiposDaTrilhaDaInstalacaoAsync(id)).Should().NotContain("INSTALACAO_SEM_ACEITE_DO_TERMO");
        (await TiposDaTrilhaDaConcessaoAsync(id, Diogo)).Should().NotContain("INSTALACAO_SEM_ACEITE_DO_TERMO");
    }

    [Fact(DisplayName = "A instalação com termo vigente segue sem registrar exceção")]
    public async Task ComTermoVigente_SegueSemRegistrarExcecao()
    {
        await TermoNoHostDeTeste.PublicarAsync(Fixture.Factory.Services, "anterior à instalação");

        Guid id = await ConfirmarAsync();

        (await TiposDaTrilhaDaInstalacaoAsync(id)).Should().NotContain("INSTALACAO_SEM_ACEITE_DO_TERMO");
        (await TiposDaTrilhaDaConcessaoAsync(id, Diogo)).Should().NotContain("INSTALACAO_SEM_ACEITE_DO_TERMO");
        (await ListarGestoresAtivosAsync()).Should().HaveCount(2);
    }

    private async Task<Guid> ConfirmarAsync()
    {
        using HttpClient paulo = Cliente(Paulo);
        (Guid id, string codigo) = await ChegarAoCodigoEnviadoAsync(paulo);
        (await EnviarAsync(paulo, HttpMethod.Post, $"{Rota}/confirmacao", new { codigo })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        return id;
    }
}
