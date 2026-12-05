namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

public sealed class ExcluiFormaDeAceiteDosTermosTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261205020447_AcrescentaQuatroFontesDeRendaDaFamilia";
    private const string Atual = "20261205160720_ExcluiFormaDeAceiteDosTermos";
    private const string ResumoAntigo = "8f17b3ca5a5aba9a4e4a62455f4238be3ca93c10ba9dc8c87ecf45d70b461993";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
    private MonolitoDbContext _contexto = null!;
    private IMigrator Migrador => _contexto.GetService<IMigrator>();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString()).UseSnakeCaseNamingConvention().Options;
        _contexto = new MonolitoDbContext(opcoes);
        await PreRequisitosDoBanco.AplicarAsync(_contexto);
        await Migrador.MigrateAsync(Anterior);
        await InserirTermoEVersaoAntigosAsync();
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact]
    public async Task Migrar_ComColunasERegrasExistentes_RemoveAsTresColunasEAsDuasRegras()
    {
        (await ContarColunasAsync()).Should().Be(3);
        (await ContarRegrasAsync()).Should().Be(2);
        await Migrador.MigrateAsync(Atual);
        (await ContarColunasAsync()).Should().Be(0);
        (await ContarRegrasAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Migrar_ComVersaoPromovida_PreservaTextoBaseLegalEResumo()
    {
        await Migrador.MigrateAsync(Atual);
        (await LerVersaoAntigaAsync()).Should().Be(("Texto antigo", "Base legal antiga", ResumoAntigo));
    }

    [Fact]
    public async Task Gravar_AposMigracao_InsereTermoEVersaoSemColunaDeFormaDeAceite()
    {
        await Migrador.MigrateAsync(Atual);
        await InserirTermoEVersaoNovosAsync();
        (await ContarVersoesNovasAsync()).Should().Be(1);
    }

    private Task<int> InserirTermoEVersaoAntigosAsync() => _contexto.Database.ExecuteSqlRawAsync($"""
        INSERT INTO configuracao.termos_de_consentimento
            (id, nome, codigo, forma_aceite_rascunho, revisado, created_at, is_deleted)
        VALUES ('11111111-1111-4111-8111-111111111111', 'Termo antigo', 'TERMO_ANTIGO',
            'REGISTRO_COM_ENDERECO_IP', false, '2026-01-01 00:00:00+00', false);
        INSERT INTO configuracao.versoes_do_termo_consentimento
            (id, termo_consentimento_id, numero, texto, base_legal, forma_aceite, hash, promovida_em, promovida_por)
        VALUES ('22222222-2222-4222-8222-222222222222', '11111111-1111-4111-8111-111111111111', 1,
            'Texto antigo', 'Base legal antiga', 'REGISTRO_COM_ENDERECO_IP', '{ResumoAntigo}', '2026-01-01 00:00:00+00', 'gestor');
        """);

    private Task<int> InserirTermoEVersaoNovosAsync() => _contexto.Database.ExecuteSqlRawAsync("""
        INSERT INTO configuracao.termos_de_consentimento
            (id, nome, codigo, revisado, created_at, is_deleted)
        VALUES ('33333333-3333-4333-8333-333333333333', 'Termo novo', 'TERMO_NOVO', false, '2026-01-01 00:00:00+00', false);
        INSERT INTO configuracao.versoes_do_termo_consentimento
            (id, termo_consentimento_id, numero, texto, base_legal, hash, promovida_em, promovida_por)
        VALUES ('44444444-4444-4444-8444-444444444444', '33333333-3333-4333-8333-333333333333', 1,
            'Texto novo', 'Base legal nova', 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '2026-01-01 00:00:00+00', 'gestor');
        """);

    private Task<long> ContarColunasAsync() => ContarAsync("""
        SELECT count(*) FROM information_schema.columns
        WHERE (table_schema, table_name, column_name) IN (
            ('configuracao', 'termos_de_consentimento', 'forma_aceite_rascunho'),
            ('configuracao', 'versoes_do_termo_consentimento', 'forma_aceite'),
            ('selecao', 'termos_exigidos_formulario', 'forma_aceite'))
        """);

    private Task<long> ContarRegrasAsync() => ContarAsync("""
        SELECT count(*) FROM pg_constraint c
        JOIN pg_class t ON t.oid = c.conrelid JOIN pg_namespace n ON n.oid = t.relnamespace
        WHERE n.nspname = 'configuracao' AND (t.relname, c.conname) IN (
            ('termos_de_consentimento', 'ck_termos_de_consentimento_forma_aceite_rascunho'),
            ('versoes_do_termo_consentimento', 'ck_versoes_do_termo_consentimento_forma_aceite'))
        """);

    private Task<long> ContarVersoesNovasAsync() => ContarAsync("""
        SELECT count(*) FROM configuracao.versoes_do_termo_consentimento v
        JOIN configuracao.termos_de_consentimento t ON t.id = v.termo_consentimento_id
        WHERE t.codigo = 'TERMO_NOVO' AND v.texto = 'Texto novo' AND v.base_legal = 'Base legal nova'
        """);

    private async Task<long> ContarAsync(string sql)
    {
        await using NpgsqlConnection conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new NpgsqlCommand(sql, conexao);
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    private async Task<(string Texto, string BaseLegal, string Resumo)> LerVersaoAntigaAsync()
    {
        await using NpgsqlConnection conexao = new NpgsqlConnection(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new NpgsqlCommand("SELECT texto, base_legal, hash FROM configuracao.versoes_do_termo_consentimento WHERE id = '22222222-2222-4222-8222-222222222222'", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        (await leitor.ReadAsync()).Should().BeTrue();
        return (leitor.GetString(0), leitor.GetString(1), leitor.GetString(2));
    }
}
