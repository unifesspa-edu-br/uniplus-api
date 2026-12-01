namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Npgsql;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConferenciasDosArquivosTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDosArquivosDaInscricao _cenario = new(fixture);

    [Theory(DisplayName = "O arquivo deve apontar para um documento ou estar solto com apresentação e exigência")]
    [InlineData("situacao = 'VERIFICADO', apresentacao_da_alteracao_id = @alteracao")]
    [InlineData("situacao = 'VERIFICADO', apresentacao_id = NULL")]
    [InlineData("situacao = 'RETIRADO', apresentado_em = @instante, exigencia_id = @exigencia")]
    [InlineData("situacao = 'SUBSTITUIDO', apresentacao_id = NULL, exigencia_id = @exigencia")]
    public async Task Arquivo_LigacaoInvalida_BancoRecusa(string alteracao)
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.ExecutarAsync($"UPDATE selecao.arquivos_da_apresentacao SET {alteracao} WHERE id = @arquivo");

        PostgresException erro = (await gravar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_documento_ou_solto");
    }

    [Theory(DisplayName = "Arquivo substituído ou retirado exige data de apresentação")]
    [InlineData("SUBSTITUIDO")]
    [InlineData("RETIRADO")]
    public async Task ArquivoSolto_SemDataDeApresentacao_BancoRecusa(string situacao)
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.ExecutarAsync($"UPDATE selecao.arquivos_da_apresentacao SET situacao = '{situacao}', apresentacao_id = NULL, exigencia_id = @exigencia WHERE id = @arquivo");

        PostgresException erro = (await gravar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_documento_ou_solto");
    }

    [Fact(DisplayName = "Arquivo substituído com data e cópias pode ficar solto")]
    public async Task ArquivoSubstituido_ComDataECopias_BancoAceita()
    {
        await _cenario.GravarAsync();
        int alterados = await _cenario.ExecutarAsync("""
            UPDATE selecao.arquivos_da_apresentacao SET situacao = 'SUBSTITUIDO', apresentacao_id = NULL,
            apresentado_em = @instante, exigencia_id = @exigencia, recurso_id = @exigencia,
            grupo_codigo = 'COMPOSICAO_FAMILIAR', membro_id = 'membro-1' WHERE id = @arquivo
            """);
        alterados.Should().Be(1);
    }

    [Theory(DisplayName = "Arquivo ligado a documento não aceita cópias da exigência ou pessoa")]
    [InlineData("exigencia_id = @exigencia")]
    [InlineData("recurso_id = @exigencia")]
    [InlineData("grupo_codigo = 'COMPOSICAO_FAMILIAR'")]
    [InlineData("membro_id = 'membro-1'")]
    public async Task ArquivoLigado_ComCopia_BancoRecusa(string copia)
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.ExecutarAsync($"UPDATE selecao.arquivos_da_apresentacao SET {copia} WHERE id = @arquivo");

        PostgresException erro = (await gravar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_copias_so_no_solto");
    }

    [Fact(DisplayName = "Arquivo de alteração em andamento não aceita data de apresentação")]
    public async Task ArquivoDaAlteracao_ComDataDeApresentacao_BancoRecusa()
    {
        await _cenario.GravarAsync();
        Func<Task> gravar = () => _cenario.ExecutarAsync("""
            UPDATE selecao.arquivos_da_apresentacao SET apresentacao_id = NULL,
            apresentacao_da_alteracao_id = @alteracao, apresentado_em = @instante WHERE id = @arquivo
            """);
        PostgresException erro = (await gravar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_arquivos_da_apresentacao_apresentado");
    }
}
