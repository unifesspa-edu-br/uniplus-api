namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.Persistencia.Migrations;
using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

public sealed class RetiraAListaVaziaDeCondicoesDasExigenciasDosRascunhosTests : IAsyncLifetime, IDisposable
{
    private readonly BancoParadoNaMigrationAnterior _banco = new("RetiraAListaVaziaDeCondicoesDasExigenciasDosRascunhos");

    public Task InitializeAsync() => _banco.InitializeAsync();
    public Task DisposeAsync() => _banco.DisposeAsync();
    public void Dispose() => _banco.Dispose();

    [Fact]
    public async Task Up_ExigenciasComCondicoesVazias_PreservaOrdemCondicoesReaisERestanteDoDocumento()
    {
        const string antes = """{"outro":{"condicoes":[]},"documentosExigidos":{"nome":"Teste","exigencias":[{"nome":"A","condicoes":[]},{"nome":"B","condicoes":[{"valor":1}]},{"nome":"C","condicoes":[]}]}}""";
        const string depois = """{"outro":{"condicoes":[]},"documentosExigidos":{"nome":"Teste","exigencias":[{"nome":"A"},{"nome":"B","condicoes":[{"valor":1}]},{"nome":"C"}]}}""";
        await InserirAsync(antes);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await ConferirAsync(depois, 8);
    }

    [Fact]
    public async Task Up_ExigenciaCondicionalComListaVazia_RetiraALista()
    {
        await InserirAsync("""{"documentosExigidos":{"exigencias":[{"chave":"documento","aplicabilidade":"CONDICIONAL","obrigatorio":true,"condicoes":[]}]}}""");
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await ConferirAsync("""{"documentosExigidos":{"exigencias":[{"chave":"documento","aplicabilidade":"CONDICIONAL","obrigatorio":true}]}}""", 8);
    }

    [Fact]
    public async Task Up_ListaComElementosDiferentes_PreservaOsDemaisElementosEOrdem()
    {
        const string antes = """{"documentosExigidos":{"exigencias":[null,1,"texto",[],{"chave":"documento","condicoes":[]},[[]],{"condicoes":[[]]}]}}""";
        const string depois = """{"documentosExigidos":{"exigencias":[null,1,"texto",[],{"chave":"documento"},[[]],{"condicoes":[[]]}]}}""";
        await InserirAsync(antes);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await ConferirAsync(depois, 8);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"documentosExigidos\":{}}")]
    [InlineData("{\"documentosExigidos\":[]}")]
    [InlineData("{\"documentosExigidos\":{\"exigencias\":{}}}")]
    [InlineData("{\"documentosExigidos\":{\"exigencias\":[null,1,\"texto\",[],[[]],{\"condicoes\":[[]]},{\"condicoes\":[1]}]}}")]
    public async Task Up_SemCondicoesVazias_PreservaDocumentoERevisao(string documento)
    {
        await InserirAsync(documento);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await ConferirAsync(documento, 7);
    }

    [Fact]
    public async Task Up_RascunhosComCondicoesDiferentes_AlteraSomenteORascunhoComListaVazia()
    {
        const string documentoVazio = """{"documentosExigidos":{"exigencias":[{"condicoes":[]}]}}""";
        const string documentoAlterado = """{"documentosExigidos":{"exigencias":[{}]}}""";
        const string documentoComCondicoes = """{"documentosExigidos":{"exigencias":[{"condicoes":[{"valor":1}]}]}}""";
        const string segundoIdentificador = "10000000-0000-4000-8000-000000000022";
        await InserirAsync(documentoVazio);
        await InserirAsync(documentoComCondicoes, segundoIdentificador);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await ConferirAsync(documentoAlterado, 8);
        await ConferirAsync(documentoComCondicoes, 7, segundoIdentificador);
    }

    [Fact]
    public async Task Up_Reaplicada_PreservaDocumentoERevisao()
    {
        const string antes = """{"documentosExigidos":{"exigencias":[[[]],{"condicoes":[]}]}}""";
        const string depois = """{"documentosExigidos":{"exigencias":[[[]],{}]}}""";
        await InserirAsync(antes);
        await _banco.Migrador.MigrateAsync(_banco.Atual);
        await _banco.AplicarNovamenteAsync(new RetiraAListaVaziaDeCondicoesDasExigenciasDosRascunhos());
        await ConferirAsync(depois, 8);
    }

    private Task<int> InserirAsync(string documento, string identificador = "10000000-0000-4000-8000-000000000021") => _banco.ExecutarSqlAsync($"""
        INSERT INTO selecao.rascunhos_processos_seletivos (id, revisao, unidade_administradora_origem_id, documento, created_at)
        VALUES ('{identificador}', 7, '10000000-0000-4000-8000-000000000099', '{documento}'::jsonb, '2026-01-01 00:00:00+00')
        """);

    private async Task ConferirAsync(string documento, int revisao, string identificador = "10000000-0000-4000-8000-000000000021") =>
        (await _banco.ContarAsync($"""
            SELECT count(*) FROM selecao.rascunhos_processos_seletivos
            WHERE id = '{identificador}' AND revisao = {revisao} AND documento = '{documento}'::jsonb
            """)).Should().Be(1);
}
