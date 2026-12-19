namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AdicionaOPreenchimentoDasVagasTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AdicionaOPreenchimentoDasVagas");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        string cenario = CenarioDasSomasDaAvaliacao.Inserir;
        await _banco.ExecutarSqlAsync(cenario[..cenario.IndexOf("INSERT INTO selecao.etapas_processo", StringComparison.Ordinal)]);
        await _banco.ExecutarSqlAsync(InserirRemanejamentoAntigo);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_ComProcessoExistente_PreservaDadosAoDescerESubir()
    {
        string[] antes = await EstadoAsync();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await EstadoAsync()).Should().Equal(antes);
        await ConferirTabelasVaziasAsync();
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await EstadoAsync()).Should().Equal(antes);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await EstadoAsync()).Should().Equal(antes);
        await ConferirTabelasVaziasAsync();
    }

    [Fact]
    public async Task Migration_ComCatalogo_CriaAsDezRegrasEsperadas()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] regras = await _banco.LerStringsAsync("""
            SELECT tipo || '|' || codigo || '|' || versao FROM selecao.regras_do_catalogo
            WHERE id BETWEEN 'd0a00000-0000-7000-8000-000000000042' AND 'd0a00000-0000-7000-8000-000000000051'
            ORDER BY id
            """);
        regras.Should().Equal(RegrasEsperadas);
    }

    [Theory]
    [InlineData("REGRA_OCUPACAO_VAGAS")]
    [InlineData("REGRA_QUADRO_REMANEJAMENTO")]
    [InlineData("REGRA_MOMENTO_REMANEJAMENTO")]
    public async Task Migration_ComTipoNovo_AceitaTipoERecusaTipoInexistente(string tipo)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.ExecutarSqlAsync(InsercaoDeRegra(tipo));
        await ConferirRecusaAsync(InsercaoDeRegra("TIPO_INEXISTENTE"), PostgresErrorCodes.CheckViolation);
    }

    [Theory]
    [InlineData("posicoes_da_ordem_de_ocupacao", "posicao", "preenchimento_das_vagas_id")]
    [InlineData("linhas_de_remanejamento", "posicao", "preenchimento_das_vagas_id")]
    [InlineData("destinos_da_vaga_remanejada", "ordem", "linha_de_remanejamento_id")]
    public async Task Migration_ComSequencias_RecusaPosicoesEModalidadesRepetidas(string tabela, string coluna, string chave)
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.ExecutarSqlAsync(InserirPreenchimento);
        if (tabela == "destinos_da_vaga_remanejada")
            await _banco.ExecutarSqlAsync(InsercaoDeSequencia("linhas_de_remanejamento", "posicao", "preenchimento_das_vagas_id", 1, "AC").Replace("gen_random_uuid()", "'90000000-0000-0000-0000-000000000001'", StringComparison.Ordinal));
        await _banco.ExecutarSqlAsync(InsercaoDeSequencia(tabela, coluna, chave, 1, "AC"));
        await ConferirRecusaAsync(InsercaoDeSequencia(tabela, coluna, chave, 1, "OUTRA"), PostgresErrorCodes.UniqueViolation);
        await ConferirRecusaAsync(InsercaoDeSequencia(tabela, coluna, chave, 2, "AC"), PostgresErrorCodes.UniqueViolation);
        await ConferirRecusaAsync(InsercaoDeSequencia(tabela, coluna, chave, 0, "OUTRA"), PostgresErrorCodes.CheckViolation);
    }

    private async Task ConferirRecusaAsync(string sql, string codigo)
    {
        Func<Task> executar = () => _banco.ExecutarSqlAsync(sql);
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(codigo);
    }

    private async Task ConferirTabelasVaziasAsync()
    {
        foreach (string tabela in new[] { "preenchimentos_das_vagas", "linhas_de_remanejamento", "posicoes_da_ordem_de_ocupacao", "destinos_da_vaga_remanejada" })
            (await _banco.ContarAsync($"SELECT count(*) FROM selecao.{tabela}")).Should().Be(0);
    }

    private Task<string[]> EstadoAsync() => _banco.LerStringsAsync("""
        SELECT jsonb_build_array(
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.processos_seletivos t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.etapas_processo t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.versoes_configuracao t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.configuracoes_de_remanejamento t),
            (SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM selecao.destinos_remanejamento t))::text
        """);

    private static string InsercaoDeRegra(string tipo) => $$"""
        INSERT INTO selecao.regras_do_catalogo
        SELECT (jsonb_populate_record(NULL::selecao.regras_do_catalogo, to_jsonb(t) ||
            jsonb_build_object('id', gen_random_uuid(), 'codigo', gen_random_uuid()::text, 'tipo', '{{tipo}}'))).*
        FROM selecao.regras_do_catalogo t LIMIT 1
        """;

    private static string InsercaoDeSequencia(string tabela, string coluna, string chave, int posicao, string modalidade) => $$"""
        INSERT INTO selecao.{{tabela}} (id, {{chave}}, {{coluna}}, modalidade_codigo, created_at)
        VALUES (gen_random_uuid(), '90000000-0000-0000-0000-000000000001', {{posicao}}, '{{modalidade}}', now())
        """;

    private const string InserirRemanejamentoAntigo = """
        INSERT INTO selecao.configuracoes_de_remanejamento
            (id, processo_seletivo_id, destino_final_codigo, regra_codigo, regra_versao, regra_hash, created_at)
        VALUES ('80000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                'AC', 'REGRA', 'v1', repeat('a', 64), now());
        INSERT INTO selecao.destinos_remanejamento
            (id, configuracao_de_remanejamento_id, modalidade_origem_codigo, modalidade_destino_codigo, ordem, created_at)
        VALUES ('80000000-0000-0000-0000-000000000002', '80000000-0000-0000-0000-000000000001',
                'LI_EP', 'AC', 1, now());
        """;

    private const string InserirPreenchimento = """
        INSERT INTO selecao.preenchimentos_das_vagas
        (id, processo_seletivo_id, regra_de_ocupacao_codigo, regra_de_ocupacao_versao, regra_de_ocupacao_hash,
         regra_do_quadro_codigo, regra_do_quadro_versao, regra_do_quadro_hash, created_at)
        VALUES ('90000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                'OCUPACAO', 'v1', repeat('a', 64), 'QUADRO', 'v1', repeat('b', 64), now())
        """;

    private static readonly string[] RegrasEsperadas =
    [
        "REGRA_OCUPACAO_VAGAS|OCUPACAO_LEI_12711|v1",
        "REGRA_OCUPACAO_VAGAS|OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA|v1",
        "REGRA_OCUPACAO_VAGAS|OCUPACAO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA|v1",
        "REGRA_OCUPACAO_VAGAS|OCUPACAO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA|v1",
        "REGRA_OCUPACAO_VAGAS|OCUPACAO_NA_ORDEM_DECLARADA|v1",
        "REGRA_QUADRO_REMANEJAMENTO|QUADRO_REMANEJAMENTO_LEI_12711|v1",
        "REGRA_QUADRO_REMANEJAMENTO|QUADRO_REMANEJAMENTO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA|v1",
        "REGRA_QUADRO_REMANEJAMENTO|QUADRO_REMANEJAMENTO_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA|v1",
        "REGRA_QUADRO_REMANEJAMENTO|QUADRO_REMANEJAMENTO_POR_ACRESCIMO_INDIGENA_E_QUILOMBOLA|v1",
        "REGRA_QUADRO_REMANEJAMENTO|QUADRO_REMANEJAMENTO_DO_CADASTRO_DAS_MODALIDADES|v1",
    ];
}
