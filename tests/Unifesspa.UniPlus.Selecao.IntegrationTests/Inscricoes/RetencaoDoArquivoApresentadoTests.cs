namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RetencaoDoArquivoApresentadoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDosArquivosDaInscricao _cenario = new(fixture);

    [Theory(DisplayName = "A data de apresentação gravada não pode ser alterada nem removida")]
    [InlineData("@instante + interval '1 day'")]
    [InlineData("NULL")]
    public async Task DataDeApresentacao_AlteradaOuRemovida_BancoRecusa(string novaData)
    {
        await PrepararArquivoApresentadoAsync();
        Func<Task> alterar = () => _cenario.ExecutarAsync($"UPDATE selecao.arquivos_da_apresentacao SET apresentado_em = {novaData} WHERE id = @arquivo");

        PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_marco");
    }

    [Fact(DisplayName = "Arquivo apresentado não pode ser apagado enquanto a inscrição existe")]
    public async Task ApagarArquivoApresentado_ComInscricaoExistente_BancoRecusa()
    {
        await PrepararArquivoApresentadoAsync();
        Func<Task> apagar = () => _cenario.ExecutarAsync("DELETE FROM selecao.arquivos_da_apresentacao WHERE id = @arquivo");

        PostgresException erro = (await apagar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_retencao");
    }

    [Fact(DisplayName = "Apagar a inscrição apaga também o arquivo apresentado")]
    public async Task ApagarInscricao_ComArquivoApresentado_ApagaArquivoEmCascata()
    {
        await PrepararArquivoApresentadoAsync();

        (await _cenario.ExecutarAsync("DELETE FROM selecao.inscricoes WHERE id = @inscricao")).Should().Be(1);
        (await _cenario.ContarArquivosAsync()).Should().Be(0);
    }

    private async Task PrepararArquivoApresentadoAsync()
    {
        await _cenario.GravarAsync();
        (await _cenario.ExecutarAsync("UPDATE selecao.arquivos_da_apresentacao SET apresentado_em = @instante WHERE id = @arquivo")).Should().Be(1);
    }
}
