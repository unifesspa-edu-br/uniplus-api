namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

public sealed class BancoDasPublicacoesComContexto : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    public string Conexao => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(Conexao).UseSnakeCaseNamingConvention().Options;
        await using MonolitoDbContext banco = new(opcoes);
        await PreRequisitosDoBanco.AplicarAsync(banco);
        await banco.Database.EnsureCreatedAsync();
        await AplicarScriptAsync(banco, "009_protecao_dos_historicos_da_inscricao.sql");
        await AplicarScriptAsync(banco, "014_chaves_da_publicacao_com_contexto.sql");
        await AplicarScriptAsync(banco, "015_publicacoes_com_contexto_somente_insercao.sql");
        await AplicarScriptAsync(banco, "019_prazos_de_recurso_somente_insercao.sql");
        await AplicarScriptAsync(banco, "026_publicacoes_do_calculo_somente_insercao.sql");
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    private static async Task AplicarScriptAsync(MonolitoDbContext banco, string nome)
    {
        string script = await RecursosDeMigracao.LerAsync(typeof(AtoDoProcessoConfiguration).Assembly, nome);
        await banco.Database.ExecuteSqlRawAsync(script);
    }

    public async Task<NpgsqlConnection> AbrirAsync()
    {
        NpgsqlConnection conexao = new(Conexao);
        await conexao.OpenAsync();
        return conexao;
    }
}
