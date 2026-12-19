namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore.Migrations.Operations;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class GravaASomasDaAvaliacaoTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("GravaASomaPonderadaEASomaDosPesosDaAvaliacao");

    public async Task InitializeAsync()
    {
        await _banco.InitializeAsync();
        await _banco.ExecutarSqlAsync(CenarioDasSomasDaAvaliacao.Inserir);
    }

    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_ComAvaliacoesAnteriores_PreencheSomasEPreservaNotas()
    {
        string[] antes = await LerAvaliacoesAsync("nota::text");
        string[] semNota = await LerSemNotaAsync("to_jsonb(avaliacoes_da_etapa)");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerSemNotaAsync("to_jsonb(avaliacoes_da_etapa) - 'soma_ponderada' - 'soma_dos_pesos'")).Should().Equal(semNota);
        (await LerAvaliacoesAsync("nota::text")).Should().Equal(antes);
        (await _banco.ContarAsync("""
            SELECT count(*) FROM selecao.avaliacoes_da_etapa WHERE
                (nota = 714.2 AND soma_ponderada = 7142 AND soma_dos_pesos = 10) OR
                (nota = 0 AND soma_ponderada = 0 AND soma_dos_pesos = 10) OR
                (nota IS NULL AND soma_ponderada IS NULL AND soma_dos_pesos IS NULL)
            """)).Should().Be(4);
    }

    [Fact]
    public async Task Preenchimento_ExecutadoNovamente_NaoAlteraAvaliacoes()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        string[] antes = await LerAvaliacoesAsync("concat_ws('|', nota, soma_ponderada, soma_dos_pesos, xmin)");
        string sql = new GravaASomaPonderadaEASomaDosPesosDaAvaliacao().UpOperations.OfType<SqlOperation>().First().Sql;
        await _banco.ExecutarSqlAsync(sql);
        (await LerAvaliacoesAsync("concat_ws('|', nota, soma_ponderada, soma_dos_pesos, xmin)")).Should().Equal(antes);
    }

    [Theory]
    [InlineData("peso")]
    [InlineData("lancamento")]
    [InlineData("nota")]
    public async Task Migration_ComDadosIncompletosOuDivergentes_DesfazAlteracoes(string defeito)
    {
        await _banco.ExecutarSqlAsync(Alteracao(defeito));
        Func<Task> migrar = () => _banco.Migrador.MigrateAsync(_banco.Atual);
        PostgresException erro = (await migrar.Should().ThrowAsync<PostgresException>()).Which;
        erro.MessageText.Should().Contain(defeito == "nota" ? "A nota diverge das somas" : "Não foi possível preencher as somas");
        (await _banco.ContarAsync("""
            SELECT count(*) FROM information_schema.columns WHERE table_schema = 'selecao'
              AND table_name = 'avaliacoes_da_etapa' AND column_name IN ('soma_ponderada', 'soma_dos_pesos')
            """)).Should().Be(0);
    }

    [Fact]
    public async Task Migration_ComNotaSemSomas_RestricaoRecusa()
    {
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        Func<Task> alterar = () => _banco.ExecutarSqlAsync("""
            UPDATE selecao.avaliacoes_da_etapa SET soma_ponderada = NULL, soma_dos_pesos = NULL WHERE nota = 714.2
            """);
        PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
        erro.ConstraintName.Should().Be("ck_avaliacoes_da_etapa_somas");
    }

    private Task<string[]> LerAvaliacoesAsync(string campo) => _banco.LerStringsAsync(
        $"SELECT coalesce(({campo})::text, '<nulo>') FROM selecao.avaliacoes_da_etapa ORDER BY id");

    private Task<string[]> LerSemNotaAsync(string expressao) => _banco.LerStringsAsync(
        $"SELECT ({expressao})::text FROM selecao.avaliacoes_da_etapa WHERE nota IS NULL ORDER BY id");

    private const string RemoverAreaDoGrupoTecnologica = """
            UPDATE selecao.versoes_configuracao AS versao
            SET conteudo_da_configuracao = (
                SELECT jsonb_set(versao.conteudo_da_configuracao,
                    ARRAY['classificacao', 'quadroPesoAreaEnem', (grupo.posicao - 1)::text, 'areas'],
                    (grupo.valor->'areas') - 0)
                FROM jsonb_array_elements(versao.conteudo_da_configuracao->'classificacao'->'quadroPesoAreaEnem')
                    WITH ORDINALITY AS grupo(valor, posicao)
                WHERE grupo.valor->'grupoAreaEnem'->>'codigo' = 'TECNOLOGICA')
            """;

    private static string Alteracao(string defeito) => defeito switch
    {
        "peso" => RemoverAreaDoGrupoTecnologica,
        "lancamento" => "DELETE FROM selecao.lancamentos_de_nota WHERE inscricao_id = '50000000-0000-0000-0000-000000000001' AND item_codigo = 'REDACAO'",
        _ => "UPDATE selecao.avaliacoes_da_etapa SET nota = 714.3 WHERE nota = 714.2",
    };
}
