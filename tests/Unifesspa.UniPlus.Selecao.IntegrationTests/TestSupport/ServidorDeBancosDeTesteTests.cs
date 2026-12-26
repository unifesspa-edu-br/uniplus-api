namespace Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ObrigatoriedadesLegais;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.RolDeRegras;

public sealed class ServidorDeBancosDeTesteTests(
    InscricaoDbFixture inscricao,
    ProcessoSeletivoDbFixture processo,
    ObrigatoriedadeLegalDbFixture obrigatoriedade,
    RegraCatalogoDbFixture regra)
    : IClassFixture<InscricaoDbFixture>, IClassFixture<ProcessoSeletivoDbFixture>,
      IClassFixture<ObrigatoriedadeLegalDbFixture>, IClassFixture<RegraCatalogoDbFixture>
{
    [Fact(DisplayName = "Os primeiros pedidos, ao mesmo tempo, preparam o modelo uma vez e recebem cópias independentes")]
    public async Task CriarBancoAsync_PrimeirosPedidosAoMesmoTempo_PreparaUmaVezECopiaSemConexaoNoModelo()
    {
        int preparos = 0;
        ServidorDeBancosDeTeste servidor = new(modelo =>
        {
            Interlocked.Increment(ref preparos);
            return ExecutarAsync(modelo, "CREATE TABLE marca (origem text)");
        });

        string[] bancos = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => servidor.CriarBancoAsync()));

        preparos.Should().Be(1);
        await ConferirCopiasIndependentesAsync(bancos);
        await ConferirModeloFechadoAsync(bancos[0]);
    }

    [Fact(DisplayName = "Quando o modelo não se prepara, todo pedido recebe a mesma causa e o preparo roda uma vez")]
    public async Task CriarBancoAsync_PreparoQueFalha_DevolveAMesmaCausaATodos()
    {
        int preparos = 0;
        ServidorDeBancosDeTeste servidor = new(_ =>
        {
            Interlocked.Increment(ref preparos);
            throw new InvalidOperationException("causa de verdade");
        });

        Task<string> primeiro = servidor.CriarBancoAsync();
        Task<string> segundo = servidor.CriarBancoAsync();

        await ConferirACausaAsync(primeiro);
        await ConferirACausaAsync(segundo);
        preparos.Should().Be(1);
    }

    [Fact(DisplayName = "A cópia traz o histórico das migrações no esquema da plataforma, e não no público")]
    public async Task Fixture_DaInscricao_TrazOHistoricoNoEsquemaDaPlataforma()
    {
        (await LerAsync<long>(inscricao.ConnectionString, "SELECT count(*) FROM plataforma.\"__EFMigrationsHistory\""))
            .Should().BePositive();
        (await LerAsync<bool>(inscricao.ConnectionString, "SELECT to_regclass('public.\"__EFMigrationsHistory\"') IS NULL"))
            .Should().BeTrue();
    }

    [Fact(DisplayName = "Nenhuma fixture vê migração pendente na sua cópia")]
    public async Task Fixtures_Todas_NaoTemMigracaoPendente()
    {
        Func<UniPlusDbContext>[] fixtures =
            [inscricao.CreateDbContext, processo.CreateDbContext, () => obrigatoriedade.CreateDbContext(userId: null), regra.CreateDbContext];

        foreach (Func<UniPlusDbContext> criar in fixtures)
        {
            await using UniPlusDbContext contexto = criar();
            (await contexto.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        }
    }

    private static async Task ConferirACausaAsync(Task<string> pedido) =>
        (await FluentActions.Awaiting(() => pedido).Should().ThrowAsync<InvalidOperationException>())
            .WithMessage("*causa de verdade*").WithInnerException<InvalidOperationException>().WithMessage("causa de verdade");

    private static async Task ConferirCopiasIndependentesAsync(string[] bancos)
    {
        await ExecutarAsync(bancos[0], "INSERT INTO marca VALUES ('primeira cópia')");

        foreach (string outro in bancos.Skip(1))
        {
            (await LerAsync<long>(outro, "SELECT count(*) FROM marca")).Should().Be(0);
        }
    }

    private static async Task ConferirModeloFechadoAsync(string banco)
    {
        (await LerAsync<long>(banco, $"SELECT count(*) FROM pg_stat_activity WHERE datname = '{ServidorDeBancosDeTeste.Modelo}'"))
            .Should().Be(0);
        (await LerAsync<bool>(banco, $"SELECT datallowconn FROM pg_database WHERE datname = '{ServidorDeBancosDeTeste.Modelo}'"))
            .Should().BeFalse();
    }

    private static async Task ExecutarAsync(string conexao, string comando)
    {
        await using NpgsqlConnection aberta = new(conexao);
        await aberta.OpenAsync();
        await using NpgsqlCommand sql = new(comando, aberta);
        await sql.ExecuteNonQueryAsync();
    }

    private static async Task<T> LerAsync<T>(string conexao, string consulta)
    {
        await using NpgsqlConnection aberta = new(conexao);
        await aberta.OpenAsync();
        await using NpgsqlCommand comando = new(consulta, aberta);
        return (T)(await comando.ExecuteScalarAsync())!;
    }
}
