namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class CidadeERegimeNaCopiaDaOfertaTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine")
        .WithUsername("uniplus_test").WithPassword("uniplus_test").Build();

    public Task InitializeAsync() => _postgres.StartAsync();

    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Migration_DistribuicoesAnteriores_PreencheCopiaInclusiveDeOfertaExcluida()
    {
        await using NpgsqlConnection banco = new(_postgres.GetConnectionString());
        await banco.OpenAsync();
        await ExecutarAsync(banco, EstruturaAnterior);
        await AplicarMigrationAsync(banco);

        await ConferirDistribuicoesAsync(banco);
        await ConferirColunasDoIngressoAsync(banco);
    }

    private static async Task ConferirDistribuicoesAsync(NpgsqlConnection banco)
    {
        await using NpgsqlCommand comando = new("SELECT oferta_cidade_do_local, oferta_regime_de_turno FROM selecao.configuracoes_de_vagas ORDER BY oferta_curso_origem_id", banco);
        await using NpgsqlDataReader linhas = await comando.ExecuteReaderAsync();
        List<(string?, string?)> valores = [];
        while (await linhas.ReadAsync())
        {
            valores.Add((linhas.IsDBNull(0) ? null : linhas.GetString(0), linhas.IsDBNull(1) ? null : linhas.GetString(1)));
        }

        valores.Should().Equal(("Marabá", "INTEGRAL"), ("Xinguara", "REGULAR"), (null, null));
    }

    private async Task AplicarMigrationAsync(NpgsqlConnection banco)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).Options;
        await using MonolitoDbContext contexto = new(opcoes);
        string sql = contexto.GetService<IMigrator>().GenerateScript(
            "20261203171825_AcrescentaCursoDaListaDeEspera", "20261203181913_AcrescentaCidadeERegimeNaCopiaDaOferta");
        await ExecutarAsync(banco, sql);
    }

    private static async Task ConferirColunasDoIngressoAsync(NpgsqlConnection banco)
    {
        await using NpgsqlCommand comando = new("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'ingresso' AND table_name IN ('convocacoes', 'matriculas')
              AND column_name IN ('oferta_cidade_do_local', 'oferta_regime_de_turno')
            """, banco);
        ((long)(await comando.ExecuteScalarAsync())!).Should().Be(4);
    }

    private static async Task ExecutarAsync(NpgsqlConnection banco, string sql)
    {
        await using NpgsqlCommand comando = new(sql, banco);
        await comando.ExecuteNonQueryAsync();
    }

    private const string EstruturaAnterior = """
        CREATE SCHEMA selecao;
        CREATE SCHEMA configuracao;
        CREATE SCHEMA ingresso;
        CREATE TABLE "__EFMigrationsHistory" ("MigrationId" varchar(150) NOT NULL PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
        CREATE TABLE configuracao.locais_de_oferta (id integer PRIMARY KEY, cidade_nome text NOT NULL);
        CREATE TABLE configuracao.ofertas_de_curso (id integer PRIMARY KEY, local_oferta_id integer NOT NULL, regime_de_turno text NOT NULL, excluida boolean NOT NULL);
        CREATE TABLE selecao.configuracoes_de_vagas (oferta_curso_origem_id integer NOT NULL, oferta_curso_codigo text);
        CREATE TABLE ingresso.convocacoes (id integer PRIMARY KEY);
        CREATE TABLE ingresso.matriculas (id integer PRIMARY KEY);
        INSERT INTO configuracao.locais_de_oferta VALUES (1, 'Marabá'), (2, 'Xinguara');
        INSERT INTO configuracao.ofertas_de_curso VALUES (1, 1, 'INTEGRAL', false), (2, 2, 'REGULAR', true);
        INSERT INTO selecao.configuracoes_de_vagas VALUES (1, 'CURSO_A'), (2, 'CURSO_B'), (3, NULL);
        """;
}
