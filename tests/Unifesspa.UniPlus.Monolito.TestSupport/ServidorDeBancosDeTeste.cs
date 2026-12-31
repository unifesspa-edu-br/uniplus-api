namespace Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Monolito.Persistencia;

/// <summary>
/// Um PostgreSQL com um banco modelo preparado uma vez, copiado a cada pedido. <see cref="Comum"/> é o que serve o processo de teste
/// inteiro, com o modelo no esquema atual.
/// </summary>
/// <remarks>
/// Preparar um banco aplica todas as migrações e ocupa centenas de MB enquanto corre. Com um preparo por classe e uma classe
/// por núcleo em paralelo, a memória do processo de teste se esgota. A cópia pelo <c>TEMPLATE</c> do PostgreSQL não monta o
/// modelo do EF.
/// </remarks>
public sealed class ServidorDeBancosDeTeste : IAsyncDisposable
{
    public const string Modelo = "uniplus_modelo";

    private readonly Lazy<Task<PostgreSqlContainer>> _servidor;

    public ServidorDeBancosDeTeste(Func<string, Task> prepararOModelo, string imagem = "postgres:18-alpine")
    {
        ArgumentNullException.ThrowIfNull(prepararOModelo);
        _servidor = new(() => IniciarAsync(imagem, prepararOModelo));
    }

    /// <summary>O servidor que as fixtures usam, com o modelo no esquema atual.</summary>
    public static ServidorDeBancosDeTeste Comum { get; } = new(AplicarAsMigracoesAsync);

    /// <summary>
    /// Aponta o histórico das migrações para o esquema em que o modelo o grava, o mesmo que o host da aplicação consulta.
    /// </summary>
    public static void UsarOHistoricoDoModelo(NpgsqlDbContextOptionsBuilder npgsql)
    {
        ArgumentNullException.ThrowIfNull(npgsql);
        npgsql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, UniPlusDbContext.EsquemaDaPlataforma);
    }

    /// <summary>Cria um banco novo a partir do modelo e devolve a cadeia de conexão dele.</summary>
    public Task<string> CriarBancoAsync() => CriarAsync($" TEMPLATE {Modelo}");

    /// <summary>Cria, no mesmo servidor, um banco sem nada, e devolve a cadeia de conexão dele.</summary>
    public Task<string> CriarVazioAsync() => CriarAsync(string.Empty);

    /// <summary>Exclui um banco criado por <see cref="CriarBancoAsync"/>, encerrando as conexões que sobraram.</summary>
    public async Task ExcluirBancoAsync(string conexao)
    {
        PostgreSqlContainer servidor = await _servidor.Value.ConfigureAwait(false);
        await using (NpgsqlConnection doBanco = new(conexao))
        {
            NpgsqlConnection.ClearPool(doBanco);
        }

        string nome = new NpgsqlConnectionStringBuilder(conexao).Database!;
        await ExecutarAsync(servidor, $"DROP DATABASE {nome} WITH (FORCE)").ConfigureAwait(false);
    }

    /// <summary>Encerra o servidor. O que ninguém encerra é removido pelo Testcontainers ao fim do processo.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_servidor.IsValueCreated && _servidor.Value.IsCompletedSuccessfully)
        {
            await (await _servidor.Value.ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<string> CriarAsync(string origem)
    {
        PostgreSqlContainer servidor = await _servidor.Value.ConfigureAwait(false);
        string nome = $"teste_{Guid.NewGuid():N}";
        await ExecutarAsync(servidor, $"CREATE DATABASE {nome}{origem}").ConfigureAwait(false);
        return Conexao(servidor, nome);
    }

    private static async Task<PostgreSqlContainer> IniciarAsync(string imagem, Func<string, Task> prepararOModelo)
    {
        PostgreSqlContainer servidor = DefinirOServidor(imagem);
        try
        {
            await servidor.StartAsync().ConfigureAwait(false);
            await PrepararOModeloAsync(servidor, prepararOModelo).ConfigureAwait(false);
            return servidor;
        }
        catch (Exception causa)
        {
            // A tarefa que falhou fica guardada: toda classe que pedir um banco recebe esta mesma causa.
            throw new InvalidOperationException($"O banco modelo dos testes não foi preparado: {causa.Message}", causa);
        }
    }

    // Um servidor serve muitas classes ao mesmo tempo: as 100 conexões padrão não bastam.
    private static PostgreSqlContainer DefinirOServidor(string imagem) => new PostgreSqlBuilder(imagem)
        .WithUsername("uniplus_test")
        .WithPassword("uniplus_test")
        .WithEnvironment("POSTGRES_HOST_AUTH_METHOD", "scram-sha-256")
        .WithCommand("-c", "max_connections=500")
        .Build();

    private static async Task PrepararOModeloAsync(PostgreSqlContainer servidor, Func<string, Task> preparar)
    {
        await ExecutarAsync(servidor, $"CREATE DATABASE {Modelo}").ConfigureAwait(false);

        // Sem pool: o PostgreSQL só copia um banco em que ninguém está conectado.
        await preparar(new NpgsqlConnectionStringBuilder(Conexao(servidor, Modelo)) { Pooling = false }.ConnectionString)
            .ConfigureAwait(false);
        await ExecutarAsync(servidor, $"ALTER DATABASE {Modelo} ALLOW_CONNECTIONS false").ConfigureAwait(false);
    }

    private static async Task AplicarAsMigracoesAsync(string conexao)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(
                UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(conexao, UsarOHistoricoDoModelo)
            .Options;

        await using MonolitoDbContext contexto = new(opcoes);
        await contexto.PrepararOBancoAsync().ConfigureAwait(false);
    }

    private static string Conexao(PostgreSqlContainer servidor, string banco) =>
        new NpgsqlConnectionStringBuilder(servidor.GetConnectionString()) { Database = banco }.ConnectionString;

    private static async Task ExecutarAsync(PostgreSqlContainer servidor, string comando)
    {
        await using NpgsqlConnection conexao = new(Conexao(servidor, "postgres"));
        await conexao.OpenAsync().ConfigureAwait(false);
        await using NpgsqlCommand sql = new(comando, conexao);
        await sql.ExecuteNonQueryAsync().ConfigureAwait(false);
    }
}
