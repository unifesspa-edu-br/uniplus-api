namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class AcrescentaVersaoDasEliminacoesTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("AcrescentaVersaoDasEliminacoesPelaResolucao966");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migration_ComVersoesAnteriores_PreservaLinhasEAtualizaComentarios()
    {
        _banco.Anterior.Should().Be("20261209010819_ConfiguraFormatosELimitesDosTiposDeDocumento");
        string[] anteriores = await LerVersoesAnterioresAsync();
        anteriores.Should().HaveCount(2);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        (await LerVersoesAnterioresAsync()).Should().Equal(anteriores);
        await ConferirComentariosAsync();
    }

    private Task<string[]> LerVersoesAnterioresAsync() => _banco.LerStringsAsync("""
        SELECT codigo || '|' || base_legal || '|' || hash || '|' || xmin::text
        FROM selecao.regras_do_catalogo
        WHERE codigo IN ('ELIMINACAO_CORTE_EM_AREA', 'ELIMINACAO_ZERO_EM_AREA') AND versao = 'v1'
        ORDER BY codigo
        """);

    private async Task ConferirComentariosAsync()
    {
        string[] comentarios = await _banco.LerStringsAsync("""
            SELECT col_description(c.oid, a.attnum)
            FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            JOIN pg_attribute a ON a.attrelid = c.oid
            WHERE n.nspname = 'configuracao' AND (c.relname, a.attname) IN
                (('cursos', 'grupo_area_enem'), ('cursos', 'grupo_area_enem_rotulo'),
                 ('pesos_por_area_do_enem', 'grupo_curso'), ('pesos_por_area_do_enem', 'grupo_curso_rotulo'),
                 ('areas_dos_pesos_do_enem', 'rotulo'))
            """);
        comentarios.Should().HaveCount(5).And.OnlyContain(c => c.Contains("966/2026", StringComparison.Ordinal));
    }
}
