namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApontamentosDaClassificacao;

using AwesomeAssertions;

using Npgsql;

using NpgsqlTypes;

/// <summary>
/// Cada caso copia uma linha gravada, muda as colunas indicadas em JSON e confere a restrição do banco que a recusa. O identificador
/// terminado em 39ff não existe em nenhuma tabela.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ApontamentosDeErroRestricoesTests(ApontamentoGravadoDbFixture fixture) : IClassFixture<ApontamentoGravadoDbFixture>
{
    private const string Novo = "\"id\": \"0193d7c0-0000-7000-8000-0000000039ff\"";
    private const string Inexistente = "\"0193d7c0-0000-7000-8000-0000000039ff\"";
    private const string DoCalculo = "inscricao_id IS NULL";
    private const string DaPessoa = "inscricao_id IS NOT NULL";

    [Theory(DisplayName = "O banco recusa o apontamento fora das restrições e o que aponta para o que não existe")]
    [InlineData(DoCalculo, $$"""{{{Novo}}, "ciclo_do_item": 0}""", "ck_erros_apontados_no_calculo_ciclo")]
    [InlineData(DaPessoa, $$"""{{{Novo}}, "oferta_curso_origem_id": null}""", "ck_erros_apontados_no_calculo_alvo")]
    [InlineData(DaPessoa, $$"""{{{Novo}}, "inscricao_id": null}""", "ck_erros_apontados_no_calculo_alvo")]
    [InlineData(DoCalculo, $$"""{{{Novo}}, "texto_do_erro_cifrado": "\\x"}""", "ck_erros_apontados_no_calculo_cifra")]
    [InlineData(DoCalculo, "{}", "pk_erros_apontados_no_calculo")]
    [InlineData(DoCalculo, $$"""{{{Novo}}, "banca_id": {{Inexistente}}}""", "fk_erros_apontados_no_calculo_banca")]
    [InlineData(DoCalculo, $$"""{{{Novo}}, "item_do_edital": "outro-item"}""", "fk_erros_apontados_no_calculo_calculo")]
    [InlineData(DoCalculo, $$"""{{{Novo}}, "ciclo_do_item": 2}""", "fk_erros_apontados_no_calculo_calculo")]
    [InlineData(DaPessoa, $$"""{{{Novo}}, "inscricao_id": {{Inexistente}}}""", "fk_erros_apontados_no_calculo_participacao")]
    [InlineData(DaPessoa, $$"""{{{Novo}}, "oferta_curso_origem_id": {{Inexistente}}}""", "fk_erros_apontados_no_calculo_participacao")]
    public async Task Inserir_Apontamento_RecusaPeloNomeDaRestricao(string linha, string mudancas, string restricao)
    {
        await using NpgsqlConnection conexao = await fixture.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new($"""
            INSERT INTO selecao.erros_apontados_no_calculo
            SELECT (jsonb_populate_record(gravado, @mudancas)).* FROM selecao.erros_apontados_no_calculo AS gravado WHERE {linha} LIMIT 1
            """, conexao);
        comando.Parameters.AddWithValue("mudancas", NpgsqlDbType.Jsonb, mudancas);

        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>())
            .Which.ConstraintName.Should().Be(restricao);
    }
}
