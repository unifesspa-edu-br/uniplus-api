namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Migracoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class ExcluiDependenciasGravadasDoDadoDoCandidatoTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("ExcluiDependenciasGravadasDoDadoDoCandidato");

    public Task InitializeAsync() => _banco.InitializeAsync();

    public Task DisposeAsync() => _banco.DisposeAsync();

    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Migrar_ComDependenciasGravadas_RemoveColunaEPreservaDemaisDados()
    {
        _banco.Anterior.Should().Be("20261207152535_ExplicaOpcoesDeIdentidadeDeGeneroEOrientacaoSexual");
        (await _banco.ExecutarSqlAsync("UPDATE configuracao.dados_do_candidato SET dependencias = ARRAY['EXEMPLO'] WHERE codigo = 'IDADE_NA_DATA_DO_ENVIO'"))
            .Should().Be(1);
        string[] colunas = await ColunasAsync();
        colunas.Should().Contain("dependencias");
        string[] antes = await DadosAsync();

        await _banco.Migrador.MigrateAsync(_banco.Atual);

        (await ColunasAsync()).Should().Equal(colunas.Where(static coluna => coluna != "dependencias"));
        (await DadosAsync()).Should().Equal(antes);
    }

    private Task<string[]> ColunasAsync() => _banco.LerStringsAsync("""
        SELECT column_name::text FROM information_schema.columns
        WHERE table_schema = 'configuracao' AND table_name = 'dados_do_candidato'
        ORDER BY ordinal_position
        """);

    private Task<string[]> DadosAsync() => _banco.LerStringsAsync("""
        SELECT (to_jsonb(d) - 'dependencias')::text FROM configuracao.dados_do_candidato d ORDER BY id
        """);
}
