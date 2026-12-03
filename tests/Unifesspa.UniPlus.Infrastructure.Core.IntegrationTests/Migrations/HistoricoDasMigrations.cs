namespace Unifesspa.UniPlus.Infrastructure.Core.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia;

internal static class HistoricoDasMigrations
{
    internal static async Task VerificarAsync(string conexao)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(conexao).Options;
        await using MonolitoDbContext contexto = new(opcoes);
        string[] esperadas = contexto.GetService<IMigrationsAssembly>().Migrations.Keys.ToArray();
        List<string> registradas = await LerIdsAsync(conexao);
        registradas.Should().HaveCount(esperadas.Length);
        registradas.Should().BeEquivalentTo(esperadas);
        registradas.Should().OnlyHaveUniqueItems();
    }

    private static async Task<List<string>> LerIdsAsync(string conexao)
    {
        await using NpgsqlConnection banco = new(conexao);
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT migration_id FROM plataforma.\"__EFMigrationsHistory\"", banco);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> registradas = [];
        while (await leitor.ReadAsync())
        {
            registradas.Add(leitor.GetString(0));
        }
        return registradas;
    }
}
