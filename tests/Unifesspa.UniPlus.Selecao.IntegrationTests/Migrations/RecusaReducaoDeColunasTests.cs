namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.Ingresso.Infrastructure.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class RecusaReducaoDeColunasTests : IAsyncLifetime, IDisposable
{
    private const string NomeDaMigration = "IgualaTamanhoDasCopiasAoCadastroDeOrigem";
    private const string NomeDoScript = "recusa_reduzir_coluna_com_valor_que_nao_cabe.sql";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;
    private string _migration = null!;
    private string _anterior = null!;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options;
        _contexto = new MonolitoDbContext(opcoes);
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Theory]
    [InlineData("1.2345", "NULL", "peso")]
    [InlineData("'NaN'", "NULL", "peso")]
    [InlineData("1.00", "12.3456", "corte")]
    public async Task Preparar_ComPrecisaoIncompativel_RecusaEPreservaDados(string peso, string corte, string coluna)
    {
        await PrepararAnteriorAsync();
        await ExecutarAsync(InserirPeso(peso, corte));
        await ConferirRecusaAsync("selecao", "areas_do_quadro_de_pesos", coluna,
            $"SELECT count(*) FROM selecao.areas_do_quadro_de_pesos WHERE peso = {peso} AND corte IS NOT DISTINCT FROM {corte}::numeric");
    }

    [Theory]
    [InlineData("selecao")]
    [InlineData("ingresso")]
    public async Task Preparar_ComTextoAlemDoLimite_RecusaEPreservaDados(string esquema)
    {
        await PrepararAnteriorAsync();
        await ExecutarAsync(esquema == "selecao" ? InserirRecurso("repeat('a', 200) || ' '") : InserirConvocacao("repeat('a', 150) || ' '"));
        string tabela = esquema == "selecao" ? "recursos_ofertados" : "convocacoes";
        string coluna = esquema == "selecao" ? "recurso_nome" : "oferta_cidade_do_local";
        int tamanho = esquema == "selecao" ? 201 : 151;
        await ConferirRecusaAsync(esquema, tabela, coluna,
            $"SELECT count(*) FROM {esquema}.{tabela} WHERE {coluna} = repeat('a', {tamanho - 1}) || ' '");
    }

    [Fact]
    public async Task Preparar_ComLimitesENulo_AplicaMigration()
    {
        await PrepararAnteriorAsync();
        await ExecutarAsync(InserirPeso("99.99", "NULL"));
        await ExecutarAsync(InserirRecurso("repeat('a', 200)"));
        await ExecutarAsync(InserirConvocacao("repeat('a', 150)"));
        await _contexto.PrepararOBancoAsync();
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().Contain(_migration);
    }

    [Fact]
    public async Task Scripts_EmBancoVazio_NaoFalham()
    {
        await ExecutarScriptsAsync();
        await ExecutarScriptsAsync();
    }

    [Fact]
    public async Task Scripts_AposMigration_NaoConsultamColunasReduzidas()
    {
        await PrepararAnteriorAsync();
        await _contexto.GetService<IMigrator>().MigrateAsync(_migration);
        await _contexto.PrepararOBancoAsync();
        await ExecutarAsync(InserirPeso("1", "NULL"));
        await ExecutarAsync(InserirRecurso("'Recurso'"));
        await ExecutarAsync(InserirConvocacao("'Cidade'"));
        await ExecutarAsync(TabelasQueRecusamLeitura);
        await ExecutarScriptsAsync();
        await ExecutarScriptsAsync();
    }

    private async Task PrepararAnteriorAsync()
    {
        string[] migrations = [.. _contexto.Database.GetMigrations()];
        int indice = Array.FindIndex(migrations, m => m.EndsWith("_" + NomeDaMigration, StringComparison.Ordinal));
        indice.Should().BeGreaterThan(0, "a migration deve existir e ter uma anterior");
        _migration = migrations[indice];
        _anterior = migrations[indice - 1];
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await _contexto.GetService<IMigrator>().MigrateAsync(_anterior);
    }

    private async Task ConferirRecusaAsync(string esquema, string tabela, string coluna, string consulta)
    {
        Func<Task> preparar = () => _contexto.PrepararOBancoAsync();
        InvalidOperationException erro = (await preparar.Should().ThrowAsync<InvalidOperationException>()).Which;
        erro.Message.Should().Contain(NomeDoScript);
        erro.InnerException.Should().BeOfType<PostgresException>().Which.MessageText.Should().Contain($"{esquema}.{tabela}.{coluna}");
        (await _contexto.Database.GetAppliedMigrationsAsync()).Should().Contain(_anterior).And.NotContain(_migration);
        (await ContarAsync(consulta)).Should().Be(1);
    }

    private async Task ExecutarScriptsAsync()
    {
        await ExecutarRecursoAsync(typeof(SelecaoContribuicao).Assembly, "002_");
        await ExecutarRecursoAsync(typeof(IngressoContribuicao).Assembly, "001_");
    }

    private async Task ExecutarRecursoAsync(System.Reflection.Assembly assembly, string prefixo)
    {
        string nome = assembly.GetManifestResourceNames().Single(n => n.EndsWith(prefixo + NomeDoScript, StringComparison.Ordinal));
        await using Stream fluxo = assembly.GetManifestResourceStream(nome)!;
        using StreamReader leitor = new(fluxo);
        await ExecutarAsync(await leitor.ReadToEndAsync());
    }

    private async Task ExecutarAsync(string sql)
    {
        await using NpgsqlConnection banco = new(_postgres.GetConnectionString());
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new(sql, banco);
        await comando.ExecuteNonQueryAsync();
    }

    private async Task<long> ContarAsync(string sql)
    {
        await using NpgsqlConnection banco = new(_postgres.GetConnectionString());
        await banco.OpenAsync();
        await using NpgsqlCommand comando = new(sql, banco);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private const string TabelasQueRecusamLeitura = """
        CREATE FUNCTION public.recusar_leitura() RETURNS boolean LANGUAGE plpgsql AS $$
        BEGIN RAISE EXCEPTION 'A tabela foi lida'; END $$;
        ALTER TABLE selecao.areas_do_quadro_de_pesos RENAME TO areas_guardadas;
        CREATE VIEW selecao.areas_do_quadro_de_pesos AS
            SELECT peso, corte FROM selecao.areas_guardadas WHERE public.recusar_leitura();
        ALTER TABLE selecao.recursos_ofertados RENAME TO recursos_guardados;
        CREATE VIEW selecao.recursos_ofertados AS
            SELECT recurso_nome FROM selecao.recursos_guardados WHERE public.recusar_leitura();
        ALTER TABLE ingresso.convocacoes RENAME TO convocacoes_guardadas;
        CREATE VIEW ingresso.convocacoes AS
            SELECT oferta_cidade_do_local FROM ingresso.convocacoes_guardadas WHERE public.recusar_leitura();
        """;

    private static string InserirPeso(string peso, string corte) => $"""
        SET session_replication_role = replica;
        INSERT INTO selecao.areas_do_quadro_de_pesos (id, grupo_do_quadro_de_pesos_id, codigo, rotulo, peso, corte, created_at)
        VALUES (gen_random_uuid(), gen_random_uuid(), 'AREA', 'Área', {peso}, {corte}, now());
        """;

    private static string InserirRecurso(string nome) => $"""
        SET session_replication_role = replica;
        INSERT INTO selecao.recursos_ofertados (id, atendimento_especializado_id, recurso_origem_id, recurso_codigo, recurso_nome, created_at)
        VALUES (gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'RECURSO', {nome}, now());
        """;

    private static string InserirConvocacao(string cidade) => $"""
        SET session_replication_role = replica;
        INSERT INTO ingresso.convocacoes (id, chamada_id, inscricao_id, candidato_id, protocolo, status, posicao,
            oferta_curso_codigo, oferta_curso_nome, oferta_curso_grau, oferta_unidade_ofertante_nome, oferta_turnos,
            oferta_cidade_do_local, oferta_regime_de_turno, modalidade_codigo, modalidade_nome, created_at, is_deleted)
        VALUES (gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'PROTOCOLO', 'PENDENTE', 1,
            'CURSO', 'Curso', 'Grau', 'Unidade', ARRAY['MANHA'], {cidade}, 'REGULAR', 'AC', 'Ampla concorrência', now(), false);
        """;
}
