namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class SalasDaSessaoNoPostgres : ICollectionFixture<SalasDaSessaoFixture>
{
    internal const string Nome = "Salas da sessão com transporte interno";
}

public sealed class SalasDaSessaoFixture : MonolitoPostgresFixtureBase<CascadingApiFactory>
{
    internal GoogleDasSalasDeTeste Google { get; } = new();
    internal ConexoesDasSalas Conexoes { get; } = new();

    protected override CascadingApiFactory CreateFactory(string connectionString) => new(connectionString, Configurar);

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        await UnidadesDeTesteNoCadastro.SemearAsync(Factory.Services);
    }

    private void Configurar(IServiceCollection servicos)
    {
        servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(Conexoes));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IAgendaDoGoogle>(Google));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ISalasDoGoogle>(Google));
        servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IChamadasPublicadasReader>(
            new EnvioTerminadoAnteontem(() => AssuncaoPelaRotaDeTeste.CriarContexto(this))));
    }
}

internal sealed class ConexoesDasSalas : DbConnectionInterceptor
{
    private int _aberturas;
    internal string Nome { get; } = $"teste-salas-{Guid.NewGuid():N}";
    internal int Aberturas => Volatile.Read(ref _aberturas);

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using DbCommand comando = ComandoDeNome(connection);
        comando.ExecuteNonQuery();
        Interlocked.Increment(ref _aberturas);
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        await using DbCommand comando = ComandoDeNome(connection);
        await comando.ExecuteNonQueryAsync(cancellationToken);
        Interlocked.Increment(ref _aberturas);
    }

    private DbCommand ComandoDeNome(DbConnection connection)
    {
        DbCommand comando = connection.CreateCommand();
        comando.CommandText = "SELECT set_config('application_name', @nome, false)";
        DbParameter parametro = comando.CreateParameter();
        parametro.ParameterName = "nome";
        parametro.Value = Nome;
        comando.Parameters.Add(parametro);
        return comando;
    }
}
