namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using AwesomeAssertions;

using Npgsql;

using NpgsqlTypes;

/// <summary>
/// Cada caso copia uma linha gravada, muda as colunas indicadas em JSON e confere a restrição do banco que a recusa. O identificador
/// terminado em 39ff não existe em nenhuma tabela.
/// </summary>
[Trait("Category", "Integration")]
public sealed class PareceresDaClassificacaoRestricoesTests(ParecerGravadoDbFixture fixture) : IClassFixture<ParecerGravadoDbFixture>
{
    private const string Novo = "\"id\": \"0193d7c0-0000-7000-8000-0000000039ff\"";
    private const string Inexistente = "\"0193d7c0-0000-7000-8000-0000000039ff\"";
    private const string Substituido = "texto_complementar_cifrado IS NOT NULL";
    private const string Substituto = "substitui_id IS NOT NULL";

    [Theory]
    [InlineData("true", """{"ciclo_do_item": 0}""", "ck_pareceres_da_classificacao_ciclo")]
    [InlineData("true", """{"sentido": "INVALIDO"}""", "ck_pareceres_da_classificacao_sentido")]
    [InlineData(Substituido, """{"sentido": "FAVORAVEL"}""", "ck_pareceres_da_classificacao_texto")]
    [InlineData(Substituido, """{"texto_complementar_cifrado": "\\x"}""", "ck_pareceres_da_classificacao_cifra")]
    [InlineData(Substituido, $$"""{{{Novo}}, "substitui_id": {{Inexistente}}}""", "ck_pareceres_da_classificacao_substitui")]
    [InlineData("true", "{}", "pk_pareceres_da_classificacao")]
    [InlineData(Substituido, $$"""{{{Novo}}}""", "ux_pareceres_da_classificacao_primeiro")]
    [InlineData(Substituto, $$"""{{{Novo}}}""", "ux_pareceres_da_classificacao_substitui")]
    public Task Inserir_Pareceres_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("pareceres_da_classificacao", linha, mudancas, restricao);

    [Theory(DisplayName = "O parecer só aponta para motivo, banca, versão e parecer anterior que existem no processo")]
    [InlineData("motivo_id", "fk_pareceres_da_classificacao_motivo")]
    [InlineData("banca_id", "fk_pareceres_da_classificacao_banca")]
    [InlineData("versao_configuracao_id", "fk_pareceres_da_classificacao_versao")]
    [InlineData("substitui_id", "fk_pareceres_da_classificacao_anterior")]
    public Task Inserir_VinculoInexistente_RecusaPeloNomeDaRestricao(string coluna, string restricao) =>
        ExigirRecusaDoVinculoAsync($$"""{"{{coluna}}": {{Inexistente}}}""", restricao);

    [Theory(DisplayName = "O parecer com inscrição, item ou ciclo que não são do cálculo dele é recusado")]
    [InlineData($$"""{"substitui_id": null, "inscricao_id": {{Inexistente}}}""", "fk_pareceres_da_classificacao_inscricao")]
    [InlineData("""{"substitui_id": null, "item_do_edital": "outro-item"}""", "fk_pareceres_da_classificacao_calculo")]
    [InlineData("""{"substitui_id": null, "ciclo_do_item": 2}""", "fk_pareceres_da_classificacao_calculo")]
    public Task Inserir_DadoDeOutroCalculo_RecusaPeloNomeDaRestricao(string mudancas, string restricao) => ExigirRecusaDoVinculoAsync(mudancas, restricao);

    [Theory]
    [InlineData("ordem = 1", """{"ordem": 0, "item": "outro"}""", "ck_itens_descumpridos_do_parecer_ordem")]
    [InlineData("ordem = 1", """{"ordem": 9, "item": ""}""", "ck_itens_descumpridos_do_parecer_item")]
    [InlineData("ordem = 1", """{"ordem": 9, "item": " 3.8"}""", "ck_itens_descumpridos_do_parecer_item")]
    [InlineData("ordem = 1", """{"item": "outro"}""", "pk_itens_descumpridos_do_parecer")]
    [InlineData("ordem = 1", """{"ordem": 9}""", "ux_itens_descumpridos_do_parecer_item")]
    [InlineData("ordem = 1", $$"""{"parecer_id": {{Inexistente}}}""", "fk_itens_descumpridos_do_parecer_parecer")]
    public Task Inserir_Itens_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao) =>
        ExigirRecusaAsync("itens_descumpridos_do_parecer", linha, mudancas, restricao);

    // O parecer novo substitui o único que ninguém substituiu: assim só a mudança do caso é recusada, e não um índice único.
    private async Task ExigirRecusaDoVinculoAsync(string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new("""
            INSERT INTO selecao.pareceres_da_classificacao
            SELECT (jsonb_populate_record(gravado, jsonb_build_object('id', gen_random_uuid(), 'substitui_id', gravado.id) || @mudancas)).*
            FROM selecao.pareceres_da_classificacao AS gravado WHERE gravado.substitui_id IS NOT NULL
            """, conexao);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);
        await ExigirRecusaAsync(comando, restricao);
    }

    private async Task ExigirRecusaAsync(string tabela, string linha, string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"""
            INSERT INTO selecao.{tabela}
            SELECT (jsonb_populate_record(gravada, @mudancas)).* FROM selecao.{tabela} AS gravada WHERE {linha} LIMIT 1
            """, conexao);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);
        await ExigirRecusaAsync(comando, restricao);
    }

    private static async Task ExigirRecusaAsync(NpgsqlCommand comando, string restricao) =>
        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be(restricao);
}
