namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class ApagaModeloPorProcessoTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261207151027_AcrescentaApresentacaoDosAnexosNoEdital";
    private const string Recurso = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Scripts.Pre.001_recusa_apagar_modelo_por_processo.sql";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;
    private IMigrator Migrador => _contexto.GetService<IMigrator>();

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

    [Fact]
    public async Task Migrar_SemModelo_ApagaEstruturaAntiga()
    {
        await PrepararAnteriorAsync();
        await ExecutarPreAsync();
        await Migrador.MigrateAsync();
        await ConferirEstruturaAsync(false);
    }

    [Fact]
    public async Task Pre_ComLinhaDeModelo_RecusaEPreservaEstruturaELinha()
    {
        await PrepararAnteriorAsync();
        await ExecutarAsync(InserirModelo);
        await ConferirRecusaAsync("modelos_de_documento", "true");
    }

    [Theory]
    [InlineData("modelo_id", "gen_random_uuid()")]
    [InlineData("modelo_nome_arquivo", "'modelo.pdf'")]
    [InlineData("modelo_formato", "'PDF'")]
    [InlineData("modelo_hash_sha256", "'resumo'")]
    public async Task Pre_ComCampoDeModeloNaExigencia_RecusaEPreservaEstruturaELinha(string coluna, string valor)
    {
        await PrepararAnteriorAsync();
        await ExecutarAsync(InserirExigencia(coluna, valor));
        await ConferirRecusaAsync("documentos_exigidos", $"{coluna} IS NOT NULL");
    }

    [Fact]
    public async Task Pre_DuasVezesEmBancoVazio_NaoFalha()
    {
        await ExecutarPreAsync();
        await ExecutarPreAsync();
    }

    [Fact]
    public async Task Pre_DuasVezesDepoisDaMigration_NaoFalha()
    {
        await PrepararAnteriorAsync();
        await ExecutarPreAsync();
        await Migrador.MigrateAsync();
        await ConferirEstruturaAsync(false);
        await ExecutarPreAsync();
        await ExecutarPreAsync();
    }

    [Fact]
    public async Task Desfazer_AposApagarEstrutura_RecriaEstruturaVazia()
    {
        await PrepararAnteriorAsync();
        await ExecutarPreAsync();
        await Migrador.MigrateAsync();
        await ConferirEstruturaAsync(false);
        await Migrador.MigrateAsync(Anterior);
        await ConferirEstruturaAsync(true);
        (await ContarAsync("SELECT count(*) FROM selecao.modelos_de_documento")).Should().Be(0);
        (await ContarAsync("SELECT count(*) FROM selecao.documentos_exigidos WHERE modelo_id IS NOT NULL")).Should().Be(0);
    }

    private async Task PrepararAnteriorAsync()
    {
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await Migrador.MigrateAsync(Anterior);
        await ConferirEstruturaAsync(true);
    }

    private async Task ConferirRecusaAsync(string tabela, string condicao)
    {
        Func<Task> executar = ExecutarPreAsync;
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.MessageText.Should().Contain("Implantação recusada").And.Contain("1").And.Contain("0");
        await ConferirEstruturaAsync(true);
        (await ContarAsync($"SELECT count(*) FROM selecao.{tabela} WHERE {condicao}")).Should().Be(1);
    }

    private async Task ConferirEstruturaAsync(bool existe)
    {
        (await ContarAsync("SELECT count(*) FROM pg_class WHERE oid = to_regclass('selecao.modelos_de_documento')"))
            .Should().Be(existe ? 1 : 0);
        (await ContarAsync(ConsultaColunas)).Should().Be(existe ? 4 : 0);
        (await ContarAsync(ConsultaRestricao)).Should().Be(existe ? 1 : 0);
    }

    private async Task ExecutarPreAsync()
    {
        await using Stream fluxo = typeof(SelecaoContribuicao).Assembly.GetManifestResourceStream(Recurso)!;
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

    private const string ConsultaColunas = """
        SELECT count(*) FROM information_schema.columns WHERE table_schema = 'selecao'
        AND table_name = 'documentos_exigidos'
        AND column_name IN ('modelo_id', 'modelo_nome_arquivo', 'modelo_formato', 'modelo_hash_sha256')
        """;

    private const string ConsultaRestricao = """
        SELECT count(*) FROM pg_constraint WHERE conrelid = to_regclass('selecao.documentos_exigidos')
        AND conname = 'ck_documentos_exigidos_modelo_formato'
        """;

    private const string InserirModelo = """
        INSERT INTO selecao.modelos_de_documento
            (id, processo_seletivo_id, nome_arquivo, formato, object_key, situacao, expira_em, created_at)
        VALUES (gen_random_uuid(), gen_random_uuid(), 'modelo.pdf', 'PDF', 'modelo', 'PENDENTE', now(), now())
        """;

    private static string InserirExigencia(string coluna, string valor) => $"""
        SET session_replication_role = replica;
        INSERT INTO selecao.documentos_exigidos
            (id, chave_local, processo_seletivo_id, exigido_na_fase_id, formulario_codigo, tipo_documento_origem_id,
             tipo_documento_codigo, tipo_documento_nome, tipo_documento_categoria, classificacao_protecao,
             finalidade_tratamento, hipotese_legal, dados_comprovados, aplicabilidade, obrigatorio,
             formatos_permitidos_qualquer, {coluna}, created_at)
        VALUES (gen_random_uuid(), 'DOCUMENTO', gen_random_uuid(), gen_random_uuid(), 'FORMULARIO', gen_random_uuid(),
            'DOCUMENTO', 'Documento', 'Categoria', 'PUBLICO', 'Finalidade', 'Hipótese', ARRAY[]::text[], 'GERAL',
            true, true, {valor}, now());
        SET session_replication_role = DEFAULT;
        """;
}
