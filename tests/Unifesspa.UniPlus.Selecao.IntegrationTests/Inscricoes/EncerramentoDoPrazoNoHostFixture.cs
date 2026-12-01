namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class EncerramentoDoPrazoNoHostColecao : ICollectionFixture<EncerramentoDoPrazoNoHostFixture>
{
    public const string Nome = "encerramento-do-prazo-no-host";
}

public sealed class EncerramentoDoPrazoNoHostFixture : IAsyncLifetime, IAsyncDisposable
{
    private readonly AmbienteDoHostDoMonolito _ambiente = new();

    public InscricaoDbFixture Banco { get; } = new();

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
