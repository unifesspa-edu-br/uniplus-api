namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;

public sealed class AtualizaBaseLegalDasModalidadesTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine")
        .WithUsername("uniplus_test").WithPassword("uniplus_test").Build();

    public Task InitializeAsync() => _postgres.StartAsync();
    public Task DisposeAsync() => _postgres.DisposeAsync().AsTask();

    [Fact]
    public async Task Migration_ComBasesAntigas_CorrigeModalidadesERegras()
    {
        await using NpgsqlConnection banco = await PrepararBancoAsync();
        await ExecutarAsync(banco, GerarSql());
        await ConferirModalidadesAsync(banco);
        await ConferirRegrasAsync(banco);
    }

    [Theory]
    [InlineData("AC_PCD")]
    [InlineData("AC_I")]
    [InlineData("AC_Q")]
    public async Task Migration_ComModalidadeEditada_PreservaEdicao(string codigo)
    {
        await using NpgsqlConnection banco = await PrepararBancoAsync();
        await AlterarBaseAsync(banco, "configuracao.modalidades", codigo, "Texto editado manualmente");
        string versao = await ConsultarVersaoAsync(banco, "configuracao.modalidades", codigo);
        await ExecutarAsync(banco, GerarSql());
        (await ConsultarBaseAsync(banco, "configuracao.modalidades", codigo)).Should().Be("Texto editado manualmente");
        (await ConsultarVersaoAsync(banco, "configuracao.modalidades", codigo)).Should().Be(versao);
    }

    [Theory]
    [InlineData("DISTRIBUICAO_INSTITUCIONAL")]
    [InlineData("DISTRIBUICAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA")]
    [InlineData("DISTRIBUICAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA")]
    public async Task Migration_ComRegraEditada_PreservaBaseEHash(string codigo)
    {
        await using NpgsqlConnection banco = await PrepararBancoAsync();
        await AlterarBaseAsync(banco, "selecao.regras_do_catalogo", codigo, "Texto editado manualmente");
        string hash = await ConsultarHashAsync(banco, codigo);
        string versao = await ConsultarVersaoAsync(banco, "selecao.regras_do_catalogo", codigo);
        await ExecutarAsync(banco, GerarSql());
        (await ConsultarBaseAsync(banco, "selecao.regras_do_catalogo", codigo)).Should().Be("Texto editado manualmente");
        (await ConsultarHashAsync(banco, codigo)).Should().Be(hash);
        (await ConsultarVersaoAsync(banco, "selecao.regras_do_catalogo", codigo)).Should().Be(versao);
    }

    [Fact]
    public async Task Migration_Reaplicada_NaoAlteraRegistrosCorrigidos()
    {
        await using NpgsqlConnection banco = await PrepararBancoAsync();
        string sql = GerarSql();
        await ExecutarAsync(banco, sql);
        string versoes = await ConsultarVersoesAsync(banco);
        await ExecutarAsync(banco, "DELETE FROM \"__EFMigrationsHistory\"");
        await ExecutarAsync(banco, sql);
        (await ConsultarVersoesAsync(banco)).Should().Be(versoes);
        await ConferirModalidadesAsync(banco);
        await ConferirRegrasAsync(banco);
    }

    [Fact]
    public async Task Migration_ComRegrasJaCorrigidas_NaoTocaNasRegras()
    {
        await using NpgsqlConnection banco = await PrepararBancoAsync();
        await ExecutarAsync(banco, "UPDATE selecao.regras_do_catalogo SET base_legal = 'Base já corrigida', hash = 'hash preservado'");
        string versoes = await ConsultarVersoesAsync(banco);
        await ExecutarAsync(banco, GerarSql());
        foreach (RegraCatalogoSeedItem item in RegrasAlteradas())
        {
            (await ConsultarBaseAsync(banco, "selecao.regras_do_catalogo", item.Codigo)).Should().Be("Base já corrigida");
            (await ConsultarHashAsync(banco, item.Codigo)).Should().Be("hash preservado");
        }
        (await ConsultarVersoesDasRegrasAsync(banco)).Should().Be(versoes.Split('|')[1]);
    }

    private async Task<NpgsqlConnection> PrepararBancoAsync()
    {
        NpgsqlConnection banco = new(_postgres.GetConnectionString());
        await banco.OpenAsync();
        await ExecutarAsync(banco, Estrutura);
        foreach (RegraCatalogoSeedItem item in RegrasAlteradas())
        {
            await InserirRegraAnteriorAsync(banco, RegraAnterior(item));
        }
        return banco;
    }

    private string GerarSql()
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).Options;
        using MonolitoDbContext contexto = new(opcoes);
        return contexto.GetService<IMigrator>().GenerateScript(
            "20261205160720_ExcluiFormaDeAceiteDosTermos", "20261205164515_AtualizaBaseLegalDasModalidadesDeAcaoAfirmativa");
    }

    private static async Task InserirRegraAnteriorAsync(NpgsqlConnection banco, RegraCatalogoSeedItem anterior)
    {
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.regras_do_catalogo VALUES
            (@id, @codigo, 'v1', @base, @hash)
            """, banco);
        comando.Parameters.AddWithValue("id", anterior.Id);
        comando.Parameters.AddWithValue("codigo", anterior.Codigo);
        comando.Parameters.AddWithValue("base", anterior.BaseLegal);
        comando.Parameters.AddWithValue("hash", anterior.ComputarHash());
        await comando.ExecuteNonQueryAsync();
    }

    private static async Task ConferirModalidadesAsync(NpgsqlConnection banco)
    {
        (await ConsultarBaseAsync(banco, "configuracao.modalidades", "AC_PCD")).Should().Be("Res. CONSEPE 967/2026, art. 1º");
        (await ConsultarBaseAsync(banco, "configuracao.modalidades", "AC_I")).Should().Be("Res. CONSEPE 967/2026, art. 2º, I");
        (await ConsultarBaseAsync(banco, "configuracao.modalidades", "AC_Q")).Should().Be("Res. CONSEPE 967/2026, art. 2º, II");
    }

    private static async Task ConferirRegrasAsync(NpgsqlConnection banco)
    {
        foreach (RegraCatalogoSeedItem item in RegrasAlteradas())
        {
            (await ConsultarBaseAsync(banco, "selecao.regras_do_catalogo", item.Codigo)).Should().Be(item.BaseLegal);
            (await ConsultarHashAsync(banco, item.Codigo)).Should().Be(item.ComputarHash());
        }
    }

    private static IEnumerable<RegraCatalogoSeedItem> RegrasAlteradas() => RegraCatalogoSeed.Itens
        .Where(item => item.Codigo is "DISTRIBUICAO_INSTITUCIONAL"
            or "DISTRIBUICAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA"
            or "DISTRIBUICAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA");

    private static RegraCatalogoSeedItem RegraAnterior(RegraCatalogoSeedItem item) => item with
    {
        BaseLegal = item.Codigo switch
        {
            "DISTRIBUICAO_INSTITUCIONAL" => "Res. Unifesspa 532/2021 (vagas PcD/Indígena/Quilombola); Portaria MEC 18/2012 art. 12 (reservas suplementares e outras ações afirmativas)",
            "DISTRIBUICAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA" => "Res. Unifesspa 532/2021-CONSEPE, art. 2º (vagas por acréscimo para candidatos indígenas e quilombolas)",
            _ => "Res. Unifesspa 532/2021-CONSEPE, art. 1º (reserva de vaga para pessoa com deficiência); Portaria MEC 18/2012 art. 12",
        },
    };

    private static async Task AlterarBaseAsync(NpgsqlConnection banco, string tabela, string codigo, string baseLegal)
    {
        await using NpgsqlCommand comando = new($"UPDATE {tabela} SET base_legal = @base WHERE codigo = @codigo", banco);
        comando.Parameters.AddWithValue("base", baseLegal);
        comando.Parameters.AddWithValue("codigo", codigo);
        await comando.ExecuteNonQueryAsync();
    }

    private static async Task ExecutarAsync(NpgsqlConnection banco, string sql)
    {
        await using NpgsqlCommand comando = new(sql, banco);
        await comando.ExecuteNonQueryAsync();
    }

    private static Task<string> ConsultarBaseAsync(NpgsqlConnection banco, string tabela, string codigo) =>
        ConsultarCampoAsync(banco, tabela, codigo, "base_legal");

    private static Task<string> ConsultarHashAsync(NpgsqlConnection banco, string codigo) =>
        ConsultarCampoAsync(banco, "selecao.regras_do_catalogo", codigo, "hash");

    private static Task<string> ConsultarVersaoAsync(NpgsqlConnection banco, string tabela, string codigo) =>
        ConsultarCampoAsync(banco, tabela, codigo, "xmin::text");

    private static async Task<string> ConsultarCampoAsync(NpgsqlConnection banco, string tabela, string codigo, string campo)
    {
        await using NpgsqlCommand comando = new($"SELECT {campo} FROM {tabela} WHERE codigo = @codigo", banco);
        comando.Parameters.AddWithValue("codigo", codigo);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<string> ConsultarVersoesAsync(NpgsqlConnection banco)
    {
        await using NpgsqlCommand comando = new("""
            SELECT (SELECT string_agg(xmin::text, ',' ORDER BY codigo) FROM configuracao.modalidades)
                || '|' || (SELECT string_agg(xmin::text, ',' ORDER BY codigo) FROM selecao.regras_do_catalogo)
            """, banco);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private static async Task<string> ConsultarVersoesDasRegrasAsync(NpgsqlConnection banco)
    {
        await using NpgsqlCommand comando = new("SELECT string_agg(xmin::text, ',' ORDER BY codigo) FROM selecao.regras_do_catalogo", banco);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private const string Estrutura = """
        CREATE SCHEMA configuracao; CREATE SCHEMA selecao;
        CREATE TABLE "__EFMigrationsHistory" ("MigrationId" varchar(150) PRIMARY KEY, "ProductVersion" varchar(32) NOT NULL);
        CREATE TABLE configuracao.modalidades (codigo text, base_legal text);
        CREATE TABLE selecao.regras_do_catalogo (id uuid PRIMARY KEY, codigo text, versao text, base_legal text, hash text,
            UNIQUE (codigo, versao));
        INSERT INTO configuracao.modalidades VALUES ('AC_PCD', 'Res. 532/2021'), ('AC_I', 'Res. 532/2021'), ('AC_Q', 'Res. 532/2021');
        """;
}
