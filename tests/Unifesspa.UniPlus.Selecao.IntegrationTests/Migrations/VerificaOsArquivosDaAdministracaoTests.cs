namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Testcontainers.PostgreSql;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Configurations;

public sealed class VerificaOsArquivosDaAdministracaoTests : IAsyncLifetime, IDisposable
{
    private const string Anterior = "20261207001506_GuardaModalidadeNaConvocacao";
    private const string Examinada = "20261207021141_VerificaOsArquivosDaAdministracao";
    private const string DocumentoId = "11111111-1111-4111-8111-111111111111";
    private const string Recurso = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Scripts.004_retencao_do_documento_confirmado.sql";
    private const string DocumentoEProcesso = $"""
        INSERT INTO selecao.processos_seletivos
            (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
             tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
             unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
             unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
             localidade_nome, localidade_uf, created_at, is_deleted)
        VALUES ('22222222-2222-4222-8222-222222222222', 'Processo', 'INSCRICAO_PROPRIA', 'processo',
            '33333333-3333-4333-8333-333333333333', 'PROCESSO', 'Processo', 'UNI', 'UNI', 'uni',
            'Unidade', 'OUTRO', 'PUBLICADO', '44444444-4444-4444-8444-444444444444', '1504208',
            'Marabá', 'PA', '2026-01-01 00:00:00+00', false);
        INSERT INTO selecao.documentos_a_publicar
            (id, processo_seletivo_id, finalidade, nome_arquivo, formato, object_key, situacao, expira_em,
             tamanho_bytes, hash_sha256, confirmado_em, object_key_confirmado, created_at)
        VALUES ('{DocumentoId}', '22222222-2222-4222-8222-222222222222',
            'DOCUMENTO_DO_EDITAL', 'edital.pdf', 'PDF', 'arquivo', 'CONFIRMADO', '2026-01-02 00:00:00+00',
            1024, 'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa', '2026-01-01 00:00:00+00',
            'confirmado', '2026-01-01 00:00:00+00');
        """;
    private const string ConsultaDosGatilhos = """
            SELECT pg_get_triggerdef(oid) FROM pg_trigger
            WHERE tgrelid = 'selecao.documentos_a_publicar'::regclass
              AND tgname IN ('trg_documentos_a_publicar_retencao_delete', 'trg_documentos_a_publicar_retencao_update')
            ORDER BY tgname
            """;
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
        await AplicarRetencaoAsync();
        await InserirDocumentoAsync();
    }

    public async Task DisposeAsync()
    {
        await _contexto.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public void Dispose() => _contexto?.Dispose();

    [Fact]
    public async Task Migrar_ComDocumentoConfirmado_PreservaDocumentoERetencao()
    {
        string documento = await LerDocumentoAsync();
        string[] gatilhos = await LerGatilhosAsync();
        gatilhos.Should().ContainSingle().Which.Should().Contain("trg_documentos_a_publicar_retencao_update");
        await Migrador.MigrateAsync(Examinada);
        (await LerDocumentoAsync()).Should().Be(documento);
        (await TamanhoDaSituacaoAsync()).Should().Be(20);
        (await LerGatilhosAsync()).Should().Equal(gatilhos);
        await ConferirRetencaoAsync();
    }

    [Fact]
    public async Task Reverter_ComDocumentoConfirmado_PreservaDocumentoERetencao()
    {
        string documento = await LerDocumentoAsync();
        string[] gatilhos = await LerGatilhosAsync();
        gatilhos.Should().ContainSingle().Which.Should().Contain("trg_documentos_a_publicar_retencao_update");
        await Migrador.MigrateAsync(Examinada);
        await Migrador.MigrateAsync(Anterior);
        (await LerDocumentoAsync()).Should().Be(documento);
        (await TamanhoDaSituacaoAsync()).Should().Be(10);
        (await LerGatilhosAsync()).Should().Equal(gatilhos);
        await ConferirRetencaoAsync();
        await Migrador.MigrateAsync(Examinada);
        (await TamanhoDaSituacaoAsync()).Should().Be(20);
        (await LerGatilhosAsync()).Should().Equal(gatilhos);
    }

    [Fact]
    public async Task Migrar_BancoSemOsGatilhos_NaoCriaNenhum()
    {
        await _contexto.Database.ExecuteSqlRawAsync("""
            DROP TRIGGER IF EXISTS trg_documentos_a_publicar_retencao_delete ON selecao.documentos_a_publicar;
            DROP TRIGGER trg_documentos_a_publicar_retencao_update ON selecao.documentos_a_publicar;
            """);
        await Migrador.MigrateAsync(Examinada);
        (await TamanhoDaSituacaoAsync()).Should().Be(20);
        (await LerGatilhosAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Migrar_ComGatilhoAntigo_PreservaAteScriptPermitirExcluirDocumentoNaoCitado()
    {
        await CriarGatilhoAntigoAsync();
        string documento = await LerDocumentoAsync();
        string[] gatilhos = await LerGatilhosAsync();
        gatilhos.Should().HaveCount(2);
        await Migrador.MigrateAsync(Examinada);
        (await LerDocumentoAsync()).Should().Be(documento);
        (await LerGatilhosAsync()).Should().Equal(gatilhos);
        await ConferirRecusaAsync($"DELETE FROM selecao.documentos_a_publicar WHERE id = '{DocumentoId}'");
        await AplicarRetencaoAsync();
        (await LerGatilhosAsync()).Should().ContainSingle().Which.Should().Contain("trg_documentos_a_publicar_retencao_update");
        (await ExcluirDocumentoAsync()).Should().Be(1);
    }

    private Task<int> ExcluirDocumentoAsync() => _contexto.Database.ExecuteSqlRawAsync(
        $"DELETE FROM selecao.documentos_a_publicar WHERE id = '{DocumentoId}'");

    private Task<int> CriarGatilhoAntigoAsync() => _contexto.Database.ExecuteSqlRawAsync("""
        CREATE TRIGGER trg_documentos_a_publicar_retencao_delete
            BEFORE DELETE ON selecao.documentos_a_publicar FOR EACH ROW
            WHEN (OLD.situacao = 'CONFIRMADO')
            EXECUTE FUNCTION selecao.fn_retencao_do_documento_confirmado('ck_documentos_a_publicar_confirmado_retido');
        """);

    private async Task AplicarRetencaoAsync()
    {
        await using Stream fluxo = typeof(DocumentoAPublicarConfiguration).Assembly.GetManifestResourceStream(Recurso)!;
        using StreamReader leitor = new(fluxo);
        await _contexto.Database.ExecuteSqlRawAsync(await leitor.ReadToEndAsync());
    }

    private Task<int> InserirDocumentoAsync() => _contexto.Database.ExecuteSqlRawAsync(DocumentoEProcesso);

    private Task<string> LerDocumentoAsync() => ConsultarTextoAsync($"""
        SELECT (to_jsonb(d) - 'etag' - 'motivo_da_recusa')::text FROM selecao.documentos_a_publicar d
        WHERE id = '{DocumentoId}'
        """);

    private async Task<int> TamanhoDaSituacaoAsync() => int.Parse(await ConsultarTextoAsync("""
        SELECT character_maximum_length::text FROM information_schema.columns
        WHERE table_schema = 'selecao' AND table_name = 'documentos_a_publicar' AND column_name = 'situacao'
        """), System.Globalization.CultureInfo.InvariantCulture);

    private async Task<string[]> LerGatilhosAsync()
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(ConsultaDosGatilhos, conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> definicoes = [];
        while (await leitor.ReadAsync()) { definicoes.Add(leitor.GetString(0)); }
        return [.. definicoes];
    }

    private async Task<string> ConsultarTextoAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private Task ConferirRetencaoAsync() =>
        ConferirRecusaAsync($"UPDATE selecao.documentos_a_publicar SET situacao = 'PENDENTE' WHERE id = '{DocumentoId}'");

    private async Task ConferirRecusaAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(_postgres.GetConnectionString());
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        Func<Task> executar = async () => await comando.ExecuteNonQueryAsync();
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.Should().Be("ck_documentos_a_publicar_confirmado_retido");
    }
}
