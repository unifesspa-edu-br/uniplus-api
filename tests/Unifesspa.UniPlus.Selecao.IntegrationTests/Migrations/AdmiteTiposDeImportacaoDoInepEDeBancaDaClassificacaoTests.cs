namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AdmiteTiposDeImportacaoDoInepEDeBancaDaClassificacaoTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AdmiteTiposDeImportacaoDoInepEDeBancaDaClassificacao");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migracao_PreservaAsFasesEPrecedenciasExistentes()
    {
        (await _banco.ContarAsync("SELECT count(*) FROM configuracao.tipos_de_fase")).Should().Be(14);
        string[] antes = await EstadoAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await EstadoAsync()).Should().Equal(antes);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await EstadoAsync()).Should().Equal(antes);
    }

    [Theory]
    [InlineData("fase", "IMPORTACAO_NOTAS_INEP", "ck_tipos_de_fase_codigo_do_vocabulario", "ck_tipos_de_fase_codigo_canonico")]
    [InlineData("antecessora", "IMPORTACAO_NOTAS_INEP", "ck_precedencias_entre_fases_antecessora_do_vocabulario", "ck_precedencias_entre_fases_antecessora_canonica")]
    [InlineData("sucessora", "IMPORTACAO_NOTAS_INEP", "ck_precedencias_entre_fases_sucessora_do_vocabulario", "ck_precedencias_entre_fases_sucessora_canonica")]
    [InlineData("banca", "BANCA_AVALIACAO_CLASSIFICACAO", "ck_tipos_de_banca_codigo_do_vocabulario", "ck_tipos_de_banca_codigo_canonico")]
    public async Task Migracao_NovosCodigosEApenasCodigosDoVocabulario(string destino, string codigo, string restricaoNova, string restricaoAntiga)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await _banco.ExecutarSqlAsync(Insercao(destino, codigo))).Should().Be(1);
        await _banco.ExecutarSqlAsync(Exclusao(destino));
        await ConferirRecusaAsync(Insercao(destino, "CODIGO_INEXISTENTE"), restricaoNova);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        await ConferirRecusaAsync(Insercao(destino, codigo), restricaoAntiga);
    }

    private async Task ConferirRecusaAsync(string sql, string restricao)
    {
        Func<Task> executar = () => _banco.ExecutarSqlAsync(sql);
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.Should().Be(restricao);
    }

    private static string Insercao(string destino, string codigo) => destino switch
    {
        "fase" => InsercaoDeFase(codigo),
        "antecessora" => InsercaoDePrecedencia(codigo, "CHAMADA"),
        "sucessora" => InsercaoDePrecedencia("INSCRICAO", codigo),
        "banca" => InsercaoDeBanca(codigo),
        _ => throw new ArgumentOutOfRangeException(nameof(destino)),
    };

    private static string InsercaoDeFase(string codigo) => $$"""
        INSERT INTO configuracao.tipos_de_fase
        SELECT (jsonb_populate_record(NULL::configuracao.tipos_de_fase, to_jsonb(t) ||
            '{"id":"10000000-0000-4000-8000-000000000090","codigo":"{{codigo}}"}'::jsonb)).*
        FROM configuracao.tipos_de_fase t WHERE codigo = 'INSCRICAO'
        """;

    private static string InsercaoDePrecedencia(string antecessora, string sucessora) => $"""
        INSERT INTO configuracao.precedencias_entre_fases (id, antecessora_codigo, sucessora_codigo, created_at, is_deleted)
        VALUES ('10000000-0000-4000-8000-000000000090', '{antecessora}', '{sucessora}', '2026-01-01 00:00:00+00', false)
        """;

    private static string InsercaoDeBanca(string codigo) => $"""
        INSERT INTO configuracao.tipos_de_banca (id, codigo, nome, papel, exige_duas_ou_mais_bancas, encerra_recurso_na_primeira_instancia, tipos_de_decisao_julgados, created_at, is_deleted)
        VALUES ('10000000-0000-4000-8000-000000000090', '{codigo}', 'Banca', 'AVALIA_O_MERITO', false, false, ARRAY[]::text[], '2026-01-01 00:00:00+00', false)
        """;

    private static string Exclusao(string destino) => destino switch
    {
        "fase" => "DELETE FROM configuracao.tipos_de_fase WHERE id = '10000000-0000-4000-8000-000000000090'",
        "antecessora" or "sucessora" => "DELETE FROM configuracao.precedencias_entre_fases WHERE id = '10000000-0000-4000-8000-000000000090'",
        "banca" => "DELETE FROM configuracao.tipos_de_banca WHERE id = '10000000-0000-4000-8000-000000000090'",
        _ => throw new ArgumentOutOfRangeException(nameof(destino)),
    };

    private Task<string[]> EstadoAsync() => _banco.LerStringsAsync("""
        SELECT jsonb_build_array(
            (SELECT count(*) FROM configuracao.tipos_de_fase),
            (SELECT count(*) FROM configuracao.precedencias_entre_fases),
            (SELECT count(*) FROM configuracao.tipos_de_banca),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.tipos_de_fase t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.precedencias_entre_fases t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM configuracao.tipos_de_banca t))::text
        """);
}
