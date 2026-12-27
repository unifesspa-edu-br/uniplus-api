namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using System.Diagnostics;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Migrations.Operations;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using Xunit.Abstractions;

public sealed class SeparaAOrigemDeImportacaoDaNotaTests(ITestOutputHelper saida) : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("SeparaAOrigemDeImportacaoDaNota");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        string cenario = CenarioDasSomasDaAvaliacao.Inserir;
        await _banco.ExecutarSqlAsync(cenario[..cenario.IndexOf("INSERT INTO selecao.avaliacoes_da_etapa", StringComparison.Ordinal)]);
        await _banco.ExecutarSqlAsync(InserirOutraImportacaoEAvaliacoes);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Up_ComNotasAnteriores_PreservaCadaCampoEPermiteRepetirAConversao()
    {
        string[] antes = await LerAntesAsync();
        string[] avaliacoes = await LerAvaliacoesAsync();
        antes.Should().HaveCount(20);
        avaliacoes.Should().HaveCount(4);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerDepoisAsync()).Should().Equal(antes);
        (await LerAvaliacoesAsync()).Should().Equal(avaliacoes);
        foreach (SqlOperation operacao in new SeparaAOrigemDeImportacaoDaNota().UpOperations.OfType<SqlOperation>())
            await _banco.ExecutarSqlAsync($"BEGIN;\n{operacao.Sql}\n;\nCOMMIT;");
        (await LerDepoisAsync()).Should().Equal(antes);
        (await LerAvaliacoesAsync()).Should().Equal(avaliacoes);
    }

    [Fact]
    public async Task Down_ComNotasConvertidas_RecusaEPreservaDadosEMigration()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await AplicarProtecoesAsync();
        string[] antes = await LerEstadoConvertidoAsync();
        antes.Should().Contain(linha => linha.Contains(_banco.Atual, StringComparison.Ordinal));
        Func<Task> voltar = () => _banco.Migrador.MigrateAsync(_banco.Anterior);
        PostgresException recusa = (await voltar.Should().ThrowAsync<PostgresException>()).Which;
        recusa.SqlState.Should().Be("P0001");
        recusa.MessageText.Should().Be("A volta não é feita porque os lançamentos já estão com a origem separada; corrija com uma migration nova.");
        (await LerEstadoConvertidoAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Correcao_PeloDonoDaTabela_RestauraProtecaoAposAlterarNota()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await AplicarProtecoesAsync();
        string[] antes = await _banco.LerStringsAsync("SELECT nota::text FROM selecao.lancamentos_de_nota ORDER BY id LIMIT 1");
        antes.Should().ContainSingle();
        await _banco.ExecutarSqlAsync(CorrigirNota);
        string[] depois = await _banco.LerStringsAsync("SELECT nota::text FROM selecao.lancamentos_de_nota ORDER BY id LIMIT 1");
        depois.Should().ContainSingle().Which.Should().NotBe(antes[0]);
        Func<Task> alterar = () => _banco.ExecutarSqlAsync("UPDATE selecao.lancamentos_de_nota SET nota = nota");
        (await alterar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Theory]
    [InlineData("UPDATE selecao.lancamentos_de_nota SET nota = nota")]
    [InlineData("DELETE FROM selecao.lancamentos_de_nota")]
    [InlineData("TRUNCATE selecao.lancamentos_de_nota CASCADE")]
    [InlineData("UPDATE selecao.origens_importacao_nota SET importacao_id = importacao_id")]
    [InlineData("DELETE FROM selecao.origens_importacao_nota")]
    [InlineData("TRUNCATE selecao.origens_importacao_nota")]
    public async Task Protecao_OperacaoDeAlteracaoOuExclusao_Recusada(string sql)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await AplicarProtecoesAsync();
        Func<Task> operacao = () => _banco.ExecutarSqlAsync(sql);
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Insercao_SemOrigem_RecusadaAoConfirmar()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await AplicarProtecoesAsync();
        Func<Task> inserir = () => _banco.ExecutarSqlAsync("""
            INSERT INTO selecao.lancamentos_de_nota (id, tipo_de_origem, inscricao_id, etapa_processo_id, item_codigo, nota, situacao)
            SELECT gen_random_uuid(), tipo_de_origem, inscricao_id, etapa_processo_id, item_codigo, nota, situacao
            FROM selecao.lancamentos_de_nota LIMIT 1
            """);
        (await inserir.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Insercao_DuasOrigensSimultaneas_RecusaASegunda()
    {
        await PrepararOrigemParaInsercoesSimultaneasAsync();
        await using NpgsqlConnection primeira = new(_banco.ConnectionString);
        await using NpgsqlConnection segunda = new(_banco.ConnectionString);
        await primeira.OpenAsync();
        await segunda.OpenAsync();
        await using NpgsqlTransaction transacao = await primeira.BeginTransactionAsync();
        await using NpgsqlTransaction outra = await segunda.BeginTransactionAsync();
        await using NpgsqlCommand inserir = new(InserirOrigem, primeira, transacao);
        await using NpgsqlCommand duplicar = new(InserirOrigem, segunda, outra);
        await inserir.ExecuteNonQueryAsync();
        await ConfirmarRecusaDaSegundaOrigemAsync(duplicar, segunda, transacao);
    }

    private async Task PrepararOrigemParaInsercoesSimultaneasAsync()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await AplicarProtecoesAsync();
        await _banco.ExecutarSqlAsync("""
            DROP TRIGGER trg_origens_importacao_nota_somente_insercao ON selecao.origens_importacao_nota;
            DELETE FROM selecao.origens_importacao_nota WHERE lancamento_id = (SELECT id FROM selecao.lancamentos_de_nota ORDER BY id LIMIT 1);
            """);
    }

    private async Task ConfirmarRecusaDaSegundaOrigemAsync(
        NpgsqlCommand duplicar, NpgsqlConnection segunda, NpgsqlTransaction transacao)
    {
        Task tentativa = duplicar.ExecuteNonQueryAsync();
        bool aguardou = await EsperarBloqueioAsync(segunda);
        await transacao.CommitAsync();
        Func<Task> confirmar = () => tentativa;
        (await confirmar.Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23505");
        aguardou.Should().BeTrue();
    }

    private async Task<bool> EsperarBloqueioAsync(NpgsqlConnection segunda)
    {
        bool aguardou = false;
        for (int i = 0; i < 50 && !aguardou; i++)
        {
            aguardou = await _banco.ContarAsync($"SELECT cardinality(pg_blocking_pids({segunda.ProcessID}))::bigint") > 0;
            if (!aguardou) await Task.Delay(100);
        }
        return aguardou;
    }

    [Fact]
    public async Task Up_ComCincoMilInscricoes_InformaTempoEPreservaLancamentos()
    {
        await _banco.ExecutarSqlAsync(InserirMuitasInscricoes);
        long antes = await _banco.ContarAsync("SELECT count(*) FROM selecao.lancamentos_de_nota");
        Stopwatch relogio = Stopwatch.StartNew();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        relogio.Stop();
        saida.WriteLine($"Conversão de {antes} lançamentos: {relogio.Elapsed}.");
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.origens_importacao_nota")).Should().Be(antes);
    }

    private Task<string[]> LerAntesAsync() => _banco.LerStringsAsync(
        "SELECT to_jsonb(l)::text FROM selecao.lancamentos_de_nota l ORDER BY id");

    private Task<string[]> LerAvaliacoesAsync() => _banco.LerStringsAsync(
        "SELECT to_jsonb(a)::text FROM selecao.avaliacoes_da_etapa a ORDER BY id");

    private Task<string[]> LerDepoisAsync() => _banco.LerStringsAsync("""
        SELECT ((to_jsonb(l) - 'tipo_de_origem') || jsonb_build_object('importacao_id', o.importacao_id))::text
        FROM selecao.lancamentos_de_nota l JOIN selecao.origens_importacao_nota o ON o.lancamento_id = l.id ORDER BY l.id
        """);

    private Task<string[]> LerEstadoConvertidoAsync() => _banco.LerStringsAsync("""
        SELECT 'lancamento:' || to_jsonb(l)::text FROM selecao.lancamentos_de_nota l
        UNION ALL SELECT 'origem:' || to_jsonb(o)::text FROM selecao.origens_importacao_nota o
        UNION ALL SELECT 'avaliacao:' || to_jsonb(a)::text FROM selecao.avaliacoes_da_etapa a
        UNION ALL SELECT 'migration:' || to_jsonb(m)::text FROM "__EFMigrationsHistory" m
        ORDER BY 1
        """);

    private async Task AplicarProtecoesAsync()
    {
        await _banco.ExecutarRecursoAsync(typeof(SelecaoContribuicao).Assembly, "009_protecao_dos_historicos_da_inscricao.sql");
        await _banco.ExecutarRecursoAsync(typeof(SelecaoContribuicao).Assembly, "043_origem_da_nota_protegida.sql");
    }

    private const string CorrigirNota = """
        BEGIN;
        ALTER TABLE selecao.lancamentos_de_nota DISABLE TRIGGER trg_lancamentos_de_nota_somente_insercao;
        UPDATE selecao.lancamentos_de_nota SET nota = CASE WHEN nota = 0 THEN 1 ELSE 0 END
        WHERE id = (SELECT id FROM selecao.lancamentos_de_nota ORDER BY id LIMIT 1);
        ALTER TABLE selecao.lancamentos_de_nota ENABLE TRIGGER trg_lancamentos_de_nota_somente_insercao;
        COMMIT;
        """;

    private const string InserirOrigem = """
        INSERT INTO selecao.origens_importacao_nota (lancamento_id, tipo_de_origem, importacao_id, inscricao_id, etapa_processo_id, item_codigo)
        SELECT l.id, l.tipo_de_origem, i.importacao_id, l.inscricao_id, l.etapa_processo_id, l.item_codigo
        FROM selecao.lancamentos_de_nota l
        JOIN selecao.inscritos_da_importacao i ON i.inscricao_id = l.inscricao_id
        ORDER BY l.id LIMIT 1
        """;

    private const string InserirOutraImportacaoEAvaliacoes = """
        INSERT INTO selecao.importacoes_de_notas_do_enem
            (id, processo_seletivo_id, etapa_processo_id, edicao_codigo, leiaute_codigo, leiaute_versao,
             leiaute_hash, arquivo_hash, importado_por, importado_em, versao_configuracao_id, total_de_linhas,
             total_de_inscritos_com_nota, total_de_lancamentos, total_de_inscritos_sem_linha,
             total_de_linhas_sem_inscrito, total_de_inscritos_em_conflito)
        SELECT '30000000-0000-0000-0000-000000000002', processo_seletivo_id, etapa_processo_id,
               edicao_codigo, leiaute_codigo, leiaute_versao, leiaute_hash, repeat('c', 64), importado_por,
               now(), versao_configuracao_id, 2, 2, 10, 0, 0, 0
        FROM selecao.importacoes_de_notas_do_enem WHERE id = '30000000-0000-0000-0000-000000000001';
        INSERT INTO selecao.inscritos_da_importacao (id, importacao_id, inscricao_id, numero_de_inscricao_no_enem)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000002',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid, lpad(n::text, 12, '0')
        FROM generate_series(3, 4) n;
        INSERT INTO selecao.lancamentos_de_nota (id, importacao_id, inscricao_id, etapa_processo_id, item_codigo, nota, situacao)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000002',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid,
               '40000000-0000-0000-0000-000000000001', area, 600 + n, 'PRESENTE'
        FROM generate_series(3, 4) n CROSS JOIN
             unnest(ARRAY['CIENCIAS_DA_NATUREZA', 'CIENCIAS_HUMANAS', 'LINGUAGENS', 'MATEMATICA', 'REDACAO']) area;
        INSERT INTO selecao.avaliacoes_da_etapa
            (id, importacao_id, etapa_processo_id, inscricao_id, oferta_curso_id, grupo_area_enem_codigo,
             situacao, nota, soma_ponderada, soma_dos_pesos)
        SELECT ('60000000-0000-0000-0000-00000000000' || n)::uuid,
               CASE WHEN n <= 2 THEN '30000000-0000-0000-0000-000000000001'::uuid
                    ELSE '30000000-0000-0000-0000-000000000002'::uuid END,
               '40000000-0000-0000-0000-000000000001',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid, gen_random_uuid(), 'TECNOLOGICA',
               'APURADA', 600 + n, (600 + n) * 10, 10
        FROM generate_series(1, 4) n;
        """;

    private const string InserirMuitasInscricoes = """
        INSERT INTO selecao.inscricoes
            (id, processo_seletivo_id, cpf_indice, conta_id, emissor_token, situacao, versao_formulario_id, revisao, created_at)
        SELECT md5('inscricao' || n)::uuid, '10000000-0000-0000-0000-000000000001',
               decode(md5('indice' || n) || md5('outro' || n), 'hex'), 'conta' || n, 'emissor', 'RASCUNHO', gen_random_uuid(), 0, now()
        FROM generate_series(5, 5002) n;
        INSERT INTO selecao.inscritos_da_importacao (id, importacao_id, inscricao_id, numero_de_inscricao_no_enem)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000001', md5('inscricao' || n)::uuid, lpad(n::text, 12, '0')
        FROM generate_series(5, 5002) n;
        INSERT INTO selecao.lancamentos_de_nota (id, importacao_id, inscricao_id, etapa_processo_id, item_codigo, nota, situacao)
        SELECT gen_random_uuid(), '30000000-0000-0000-0000-000000000001', md5('inscricao' || n)::uuid,
               '40000000-0000-0000-0000-000000000001', area, 500, 'PRESENTE'
        FROM generate_series(5, 5002) n CROSS JOIN unnest(ARRAY['CIENCIAS_DA_NATUREZA', 'CIENCIAS_HUMANAS', 'LINGUAGENS', 'MATEMATICA', 'REDACAO']) area;
        """;
}
