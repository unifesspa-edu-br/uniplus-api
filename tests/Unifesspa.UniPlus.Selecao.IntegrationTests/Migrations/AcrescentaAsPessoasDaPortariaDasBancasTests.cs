namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AcrescentaAsPessoasDaPortariaDasBancasTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AcrescentaAsPessoasDaPortariaDasBancas");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await _banco.ExecutarSqlAsync(DadosAnteriores);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact(DisplayName = "A migração reúne pessoas e análises e preserva as designações")]
    public async Task Migrar_ComDesignacoesAnteriores_ConverteSemAlterarDesignacoes()
    {
        string[] designacoes = await LerDesignacoesAsync();
        designacoes.Should().HaveCount(4);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerDesignacoesAsync()).Should().Equal(designacoes);
        await ConferirPessoasAsync();
        await ConferirAnalisesAsync();
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.portarias_de_designacao WHERE data_da_portaria IS NULL")).Should().Be(1);
    }

    [Fact(DisplayName = "Um termo anterior impede a migração sem alterar os dados ou a estrutura")]
    public async Task Migrar_ComTermoAnterior_RecusaSemAlterarOBanco()
    {
        await _banco.ExecutarSqlAsync(TermoAnterior);
        string[] antes = await LerEstadoAnteriorAsync();
        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);
        (await migrar.Should().ThrowAsync<PostgresException>()).Which.MessageText
            .Should().Be("Há termos gravados no formato anterior; a conversão não os cobre.");
        (await LerEstadoAnteriorAsync()).Should().Equal(antes);
        (await _banco.Contexto.Database.GetAppliedMigrationsAsync()).Should().EndWith(_banco.Anterior);
        (await _banco.ContarAsync("SELECT count(*) FROM information_schema.tables WHERE table_schema = 'selecao' AND table_name IN ('pessoas_da_portaria', 'analises_da_portaria')")).Should().Be(0);
        (await _banco.ContarAsync("SELECT count(*) FROM information_schema.columns WHERE table_schema = 'selecao' AND table_name = 'portarias_de_designacao' AND column_name = 'data_da_portaria'")).Should().Be(0);
    }

    private async Task ConferirPessoasAsync()
    {
        string[] pessoas = await _banco.LerStringsAsync("""
            SELECT pessoa_conta_id || '|' || coalesce(pessoa_nome, '') || '|' || banca_de_inclusao_id::text
            FROM selecao.pessoas_da_portaria ORDER BY pessoa_conta_id
            """);
        pessoas.Should().Equal("conta-1|Nome recente|30000000-0000-0000-0000-000000000001",
            "conta-2|Nome revogado|30000000-0000-0000-0000-000000000003");
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.pessoas_da_portaria WHERE portaria_id = '40000000-0000-0000-0000-000000000001' AND processo_seletivo_id = '10000000-0000-0000-0000-000000000001' AND pessoa_emissor = 'emissor' AND termo_id IS NULL")).Should().Be(2);
    }

    private async Task ConferirAnalisesAsync()
    {
        string[] analises = await _banco.LerStringsAsync("""
            SELECT banca_id::text FROM selecao.analises_da_portaria
            WHERE portaria_id = '40000000-0000-0000-0000-000000000001'
              AND processo_seletivo_id = '10000000-0000-0000-0000-000000000001' ORDER BY banca_id
            """);
        analises.Should().Equal("30000000-0000-0000-0000-000000000001", "30000000-0000-0000-0000-000000000003");
        (await _banco.ContarAsync("SELECT count(*) FROM selecao.analises_da_portaria")).Should().Be(2);
    }

    private Task<string[]> LerDesignacoesAsync() => _banco.LerStringsAsync(
        "SELECT to_jsonb(d)::text FROM selecao.designacoes_na_banca d ORDER BY id");

    private Task<string[]> LerEstadoAnteriorAsync() => _banco.LerStringsAsync("""
        SELECT 'designacao:' || to_jsonb(d)::text FROM selecao.designacoes_na_banca d
        UNION ALL SELECT 'portaria:' || to_jsonb(p)::text FROM selecao.portarias_de_designacao p
        UNION ALL SELECT 'termo:' || to_jsonb(t)::text FROM selecao.termos_assinados_da_banca t
        UNION ALL SELECT 'banca:' || to_jsonb(b)::text FROM selecao.bancas b
        UNION ALL SELECT 'coluna:' || to_jsonb(c)::text FROM information_schema.columns c
            WHERE table_schema = 'selecao' AND table_name IN
                ('portarias_de_designacao', 'designacoes_na_banca', 'termos_assinados_da_banca', 'bancas')
        ORDER BY 1
        """);

    private const string TermoAnterior = """
        INSERT INTO selecao.termos_assinados_da_banca
            (id, designacao_id, situacao, tamanho_declarado_bytes, publicacoes, created_at)
        VALUES ('60000000-0000-0000-0000-000000000001', '50000000-0000-0000-0000-000000000001',
                'PENDENTE', 100, 0, now())
        """;

    private const string DadosAnteriores = """
        INSERT INTO selecao.processos_seletivos
            (id, nome, origem_candidatos, identificador_legivel, tipo_processo_origem_id, tipo_processo_codigo,
             tipo_processo_nome, unidade_administradora_sigla, unidade_administradora_codigo,
             unidade_administradora_identificador_no_endereco_web, unidade_administradora_nome,
             unidade_administradora_tipo, situacao, unidade_administradora_origem_id, localidade_codigo_ibge,
             localidade_nome, localidade_uf, created_at, is_deleted)
        VALUES ('10000000-0000-0000-0000-000000000001', 'Processo', 'INSCRICAO_PROPRIA', 'processo',
                gen_random_uuid(), 'PROCESSO', 'Processo', 'UN', 'UN', 'un', 'Unidade', 'OUTRO', 'RASCUNHO',
                gen_random_uuid(), '1504208', 'Marabá', 'PA', now(), false);
        INSERT INTO selecao.versoes_configuracao
            (id, processo_seletivo_id, numero_versao, vigente_a_partir_de, versao_do_formato, algoritmo_hash,
             bytes_da_configuracao, conteudo_da_configuracao, hash_configuracao, ato_criador_id,
             ato_criador_hash, ator_usuario_conta_id)
        VALUES ('20000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001',
                1, now(), '1', 'sha256', decode('00','hex'), '{}'::jsonb, repeat('a',64),
                gen_random_uuid(), repeat('b',64), 'conta-autora');
        INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, banca_de_origem_id)
        VALUES ('30000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', 'primeira', 'FASE', NULL),
               ('30000000-0000-0000-0000-000000000002', '10000000-0000-0000-0000-000000000001', 'cadastrada', 'FASE', '30000000-0000-0000-0000-000000000001'),
               ('30000000-0000-0000-0000-000000000003', '10000000-0000-0000-0000-000000000001', 'outra', 'FASE', NULL);
        INSERT INTO selecao.portarias_de_designacao (id, processo_seletivo_id, numero, created_at)
        VALUES ('40000000-0000-0000-0000-000000000001', '10000000-0000-0000-0000-000000000001', '1', now());
        INSERT INTO selecao.designacoes_na_banca
            (id, banca_id, portaria_id, pessoa_emissor, pessoa_conta_id, pessoa_nome, titularidade, funcao_na_banca,
             vigente_de, designada_em, designada_por_emissor, designada_por_conta_id, versao_configuracao_id,
             revogada_em, revogada_por_emissor, revogada_por_conta_id, created_at)
        VALUES
            ('50000000-0000-0000-0000-000000000001', '30000000-0000-0000-0000-000000000001', '40000000-0000-0000-0000-000000000001', 'emissor', 'conta-1', 'Nome anterior', 'TITULAR', 'INTEGRANTE', '2026-01-01', '2026-01-01', 'emissor', 'autora', '20000000-0000-0000-0000-000000000001', NULL, NULL, NULL, '2026-01-01'),
            ('50000000-0000-0000-0000-000000000002', '30000000-0000-0000-0000-000000000002', '40000000-0000-0000-0000-000000000001', 'emissor', 'conta-1', 'Nome recente', 'TITULAR', 'INTEGRANTE', '2026-01-02', '2026-01-02', 'emissor', 'autora', '20000000-0000-0000-0000-000000000001', '2026-01-03', 'emissor', 'autora', '2026-01-02'),
            ('50000000-0000-0000-0000-000000000003', '30000000-0000-0000-0000-000000000003', '40000000-0000-0000-0000-000000000001', 'emissor', 'conta-2', 'Nome revogado', 'TITULAR', 'INTEGRANTE', '2026-01-01', '2026-01-01', 'emissor', 'autora', '20000000-0000-0000-0000-000000000001', '2026-01-03', 'emissor', 'autora', '2026-01-01'),
            ('50000000-0000-0000-0000-000000000004', '30000000-0000-0000-0000-000000000003', NULL, 'emissor', 'conta-3', 'Nome em montagem', 'TITULAR', 'INTEGRANTE', '2026-01-01', NULL, NULL, NULL, NULL, NULL, NULL, NULL, '2026-01-01');
        """;
}
