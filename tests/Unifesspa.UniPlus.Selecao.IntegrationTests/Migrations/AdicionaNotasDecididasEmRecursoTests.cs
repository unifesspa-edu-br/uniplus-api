namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class AdicionaNotasDecididasEmRecursoTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AdicionaNotasDecididasEmRecurso");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        string cenario = CenarioDasSomasDaAvaliacao.Inserir;
        await _banco.ExecutarSqlAsync(cenario[..cenario.IndexOf("INSERT INTO selecao.lancamentos_de_nota", StringComparison.Ordinal)]);
        await _banco.ExecutarSqlAsync(InserirAvaliacoes);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_ComAvaliacoesAnteriores_PreservaDadosEAtribuiOrdem()
    {
        string[] antes = await LerAvaliacoesAsync("to_jsonb(a)");
        antes.Should().HaveCount(2);
        await _banco.Contexto.PrepararOBancoAsync([typeof(SelecaoContribuicao).Assembly]);
        (await LerAvaliacoesAsync("to_jsonb(a) - 'areas_da_reapuracao' - 'decisao_id' - 'edicao_codigo' - 'ordem_de_registro'"))
            .Should().Equal(antes);
        (await _banco.ContarAsync("""
            SELECT count(*) FROM selecao.avaliacoes_da_etapa
            WHERE importacao_id IS NOT NULL AND decisao_id IS NULL AND ordem_de_registro > 0
            """)).Should().Be(2);
        (await _banco.ContarAsync("SELECT count(DISTINCT ordem_de_registro) FROM selecao.avaliacoes_da_etapa")).Should().Be(2);
    }

    private Task<string[]> LerAvaliacoesAsync(string expressao) => _banco.LerStringsAsync(
        $"SELECT ({expressao})::text FROM selecao.avaliacoes_da_etapa a ORDER BY id");

    private const string InserirAvaliacoes = """
        INSERT INTO selecao.avaliacoes_da_etapa
            (id, importacao_id, etapa_processo_id, inscricao_id, oferta_curso_id, grupo_area_enem_codigo,
             situacao, nota, soma_ponderada, soma_dos_pesos)
        SELECT ('60000000-0000-0000-0000-00000000000' || n)::uuid,
               '30000000-0000-0000-0000-000000000001', '40000000-0000-0000-0000-000000000001',
               ('50000000-0000-0000-0000-00000000000' || n)::uuid, gen_random_uuid(), 'TECNOLOGICA',
               'APURADA', 600 + n, (600 + n) * 10, 10
        FROM generate_series(1, 2) n;
        """;
}
