namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class ApagaModeloPorProcessoTests : IAsyncLifetime, IDisposable
{
    private const string Recurso = "Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Scripts.Pre.001_recusa_apagar_modelo_por_processo.sql";
    private readonly BancoParadoNaMigrationAnterior _banco = new("ApagaEnvioDeModeloPorProcesso");
    private IMigrator Migrador => _banco.Migrador;

    public Task InitializeAsync() => _banco.InitializeAsync(false);
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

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
        await _banco.ExecutarSqlAsync(InserirModelo);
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
        await _banco.ExecutarSqlAsync(InserirExigencia(coluna, valor));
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
        // Vai só até a migration conferida: uma posterior que converte dado gravado não tem volta.
        await Migrador.MigrateAsync(_banco.Atual);
        await ConferirEstruturaAsync(false);
        await Migrador.MigrateAsync(_banco.Anterior);
        await ConferirEstruturaAsync(true);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.modelos_de_documento")).Should().Be(0);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.documentos_exigidos WHERE modelo_id IS NOT NULL")).Should().Be(0);
    }

    private async Task PrepararAnteriorAsync()
    {
        await _banco.MigrarParaAnteriorAsync();
        await ConferirEstruturaAsync(true);
    }

    private async Task ConferirRecusaAsync(string tabela, string condicao)
    {
        Func<Task> executar = ExecutarPreAsync;
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.MessageText.Should().Contain("Implantação recusada").And.Contain("1").And.Contain("0");
        await ConferirEstruturaAsync(true);
        (await _banco.ContarAsync($"SELECT count(*) FROM selecao.{tabela} WHERE {condicao}")).Should().Be(1);
    }

    private async Task ConferirEstruturaAsync(bool existe)
    {
        (await _banco.ContarAsync("SELECT count(*) FROM pg_class WHERE oid = to_regclass('selecao.modelos_de_documento')"))
            .Should().Be(existe ? 1 : 0);
        (await _banco.ContarAsync(ConsultaColunas)).Should().Be(existe ? 4 : 0);
        (await _banco.ContarAsync(ConsultaRestricao)).Should().Be(existe ? 1 : 0);
    }

    private Task ExecutarPreAsync() => _banco.ExecutarRecursoAsync(typeof(SelecaoContribuicao).Assembly, Recurso);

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
