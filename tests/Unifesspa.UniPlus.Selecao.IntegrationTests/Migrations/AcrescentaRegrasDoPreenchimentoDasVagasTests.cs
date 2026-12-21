namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AcrescentaRegrasDoPreenchimentoDasVagasTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AcrescentaRegrasDoPreenchimentoDasVagas");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_SemAsRegras_InsereEConservaNaReaplicacao()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await NovasRegrasAsync();
        antes.Should().HaveCount(2);
        await _banco.Migrador.MigrateAsync(_banco.Anterior);
        (await NovasRegrasAsync()).Should().BeEmpty();
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await NovasRegrasAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migration_ComDefinicaoIgualEOutroIdentificador_PreservaIdentificador()
    {
        await _banco.ExecutarSqlAsync(RegraPreexistente);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.regras_do_catalogo WHERE id = 'd0a00000-0000-7000-8000-000000000099' AND codigo = 'OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA' AND versao = 'v2'")).Should().Be(1);
    }

    [Fact]
    public async Task Migration_ComDefinicaoDivergente_RecusaSemGravar()
    {
        await _banco.ExecutarSqlAsync(RegraPreexistente);
        await _banco.ExecutarSqlAsync("UPDATE selecao.regras_do_catalogo SET base_legal = 'Divergente' WHERE id = 'd0a00000-0000-7000-8000-000000000099'");
        string[] antes = await NovasRegrasAsync();
        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);
        await migrar.Should().ThrowAsync<PostgresException>();
        (await NovasRegrasAsync()).Should().Equal(antes);
    }

    [Fact]
    public async Task Migration_ComVersaoCongelada_ConservaReferenciaEConteudo()
    {
        string cenario = CenarioDasSomasDaAvaliacao.Inserir;
        await _banco.ExecutarSqlAsync(cenario[..cenario.IndexOf("INSERT INTO selecao.etapas_processo", StringComparison.Ordinal)]);
        await _banco.ExecutarSqlAsync(VersaoCongelada);
        string[] antes = await _banco.LerStringsAsync("SELECT to_jsonb(v)::text FROM selecao.versoes_configuracao v");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await _banco.LerStringsAsync("SELECT to_jsonb(v)::text FROM selecao.versoes_configuracao v")).Should().Equal(antes);
    }

    private const string VersaoCongelada = """
        INSERT INTO selecao.versoes_configuracao
            (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
             bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id, ato_criador_hash, ator_usuario_conta_id)
        VALUES ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                1, now(), '1', 'sha256', convert_to('{"regra":{"codigo":"OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA","versao":"v1"}}', 'UTF8'),
                '{"regra":{"codigo":"OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA","versao":"v1"}}'::jsonb,
                'd8043409f4813b7a99392c8e2f1ba59b524d62cd1f5e224c3ba3acd41ad9ac7d', gen_random_uuid(), repeat('b',64), 'conta');
        """;

    private const string RegraPreexistente = """
        INSERT INTO selecao.regras_do_catalogo
            (id, codigo, versao, tipo, declaracao_da_regra, invariantes, base_legal, hash, created_at, updated_at)
        VALUES ('d0a00000-0000-7000-8000-000000000099',
                'OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA', 'v2', 'REGRA_OCUPACAO_VAGAS',
                '{"ordem_de_ocupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI","AC_PCD"]}'::jsonb,
                '["cada modalidade aparece uma única vez","a ordem cobre exatamente as modalidades da distribuição","o Quadro 3 do edital não é ordem de ocupação"]'::jsonb,
                'Portaria Normativa MEC nº 18/2012, art. 14, § 3º, na redação da Portaria MEC nº 1.127/2024, para a ordem das cotas federais. Resolução CONSEPE nº 967/2026, art. 1º, para a reserva institucional AC_PCD. Decisão do CEPS de 21/12/2026, para a ocupação da AC_PCD após as cotas federais.',
                '5daca3ecb2004f93f212fca171436b5506afa73a039b8cc76b5cb430c886bad4', '2026-01-01 00:00:00+00', NULL);
        """;

    private Task<string[]> NovasRegrasAsync() => _banco.LerStringsAsync("""
        SELECT to_jsonb(regra)::text FROM selecao.regras_do_catalogo regra
        WHERE (codigo = 'OCUPACAO_LEI_12711_COM_AMPLA_CONCORRENCIA_E_PESSOA_COM_DEFICIENCIA' AND versao = 'v2')
           OR (codigo = 'REMANEJAMENTO_NA_HORA' AND versao = 'v1') ORDER BY codigo
        """);
}
