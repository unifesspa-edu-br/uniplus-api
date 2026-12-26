namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

internal sealed class TransacoesDoPedido(IHttpContextAccessor acesso, string conexao, string rota) : DbConnectionInterceptor
{
    private int _aberturas;

    internal string Nome { get; } = $"teste-vinculo-{Guid.NewGuid():N}";
    internal string Conexao { get; } = conexao;
    internal int Aberturas => Volatile.Read(ref _aberturas);

    internal static WebApplicationFactory<HostAssemblyMarker> Instalar(WebApplicationFactory<HostAssemblyMarker> host, string rota) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.AddHttpContextAccessor();
            servicos.AdicionarServicoDeTeste(ServiceDescriptor.Singleton(provedor => new TransacoesDoPedido(
                provedor.GetRequiredService<IHttpContextAccessor>(),
                provedor.GetRequiredService<IConfiguration>().GetConnectionString("UniPlusDb")!, rota)));
            servicos.ConfigureDbContext<MonolitoDbContext>((provedor, opcoes) =>
                opcoes.AddInterceptors(provedor.GetRequiredService<TransacoesDoPedido>()));
        }));

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        if (!Corresponde()) return;
        using DbCommand comando = ComandoDeNome(connection);
        comando.ExecuteNonQuery();
        Interlocked.Increment(ref _aberturas);
    }

    public override async Task ConnectionOpenedAsync(
        DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (!Corresponde()) return;
        await using DbCommand comando = ComandoDeNome(connection);
        await comando.ExecuteNonQueryAsync(cancellationToken);
        Interlocked.Increment(ref _aberturas);
    }

    internal async Task<int> AbertasAsync()
    {
        NpgsqlConnectionStringBuilder cadeia = new(Conexao) { Pooling = false };
        await using NpgsqlConnection conexaoPropria = new(cadeia.ConnectionString);
        await conexaoPropria.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SELECT count(*)::int FROM pg_stat_activity WHERE application_name = @nome AND xact_start IS NOT NULL", conexaoPropria);
        comando.Parameters.AddWithValue("nome", Nome);
        return (int)(await comando.ExecuteScalarAsync())!;
    }

    private bool Corresponde() => acesso.HttpContext?.Request.Path.Value?.EndsWith(rota, StringComparison.OrdinalIgnoreCase) == true;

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
