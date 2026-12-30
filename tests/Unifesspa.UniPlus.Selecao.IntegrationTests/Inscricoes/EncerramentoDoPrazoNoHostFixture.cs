namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class EncerramentoDoPrazoNoHostColecao : ICollectionFixture<EncerramentoDoPrazoNoHostFixture>
{
    public const string Nome = "encerramento-do-prazo-no-host";
}

public sealed class EncerramentoDoPrazoNoHostFixture : IAsyncLifetime, IAsyncDisposable
{
    private readonly AmbienteDoHostDoMonolito _ambiente = new();

    public InscricaoDbFixture Banco { get; } = new();

    internal static void ConfigurarFalha(IServiceCollection servicos, ControleDaFalhaDeLeituraDosPrazos controle) =>
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Scoped<IEncerramentoDoPrazoRepository>(sp =>
            new RepositorioComFalhaDeLeituraDosPrazos(new EncerramentoDoPrazoRepository(sp.GetRequiredService<UniPlusDbContext>()), controle)));

    public async Task InitializeAsync()
    {
        await Task.WhenAll(Banco.InitializeAsync(), _ambiente.IniciarAsync());
        _ambiente.Configurar(Banco.ConnectionString);
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeAsync());

    public async Task DisposeAsync()
    {
        try
        {
            await _ambiente.DisposeAsync();
        }
        finally
        {
            await Banco.DisposeAsync();
        }
    }
}
