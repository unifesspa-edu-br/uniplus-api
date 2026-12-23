namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Npgsql;

/// <summary>O banco só aceita incluir a publicação do cálculo: uma por ato, com o ato e o cálculo do mesmo processo.</summary>
[Trait("Category", "Integration")]
public sealed class ProtecaoDasPublicacoesDoCalculoTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Theory(DisplayName = "A publicação do cálculo gravada não é alterada, apagada nem esvaziada")]
    [InlineData("UPDATE selecao.publicacoes_do_calculo SET calculo_id = calculo_id")]
    [InlineData("DELETE FROM selecao.publicacoes_do_calculo")]
    [InlineData("TRUNCATE selecao.publicacoes_do_calculo")]
    public async Task PublicacaoGravada_NaoMuda(string comando)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await PublicadoAsync(conexao);

        PostgresException erro = await RecusaAsync(conexao, comando);

        (erro.SqlState, erro.TableName).Should().Be((PostgresErrorCodes.CheckViolation, "publicacoes_do_calculo"));
        (await cenario.ContarAsync(conexao)).Should().Be(1);
    }

    [Fact(DisplayName = "O ato publica um só cálculo")]
    public async Task SegundoRegistroDoMesmoAto_Recusado()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await PublicadoAsync(conexao);

        (await RecusaAsync(conexao, cenario.InserirPublicacao())).ConstraintName.Should().Be("pk_publicacoes_do_calculo");
    }

    [Fact(DisplayName = "Dois atos do processo podem publicar o mesmo cálculo, como a publicação e a correção dela")]
    public async Task MesmoCalculoEmDoisAtos_Aceito()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await PublicadoAsync(conexao);
        Guid outroAto = Guid.CreateVersion7();

        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirAto(outroAto) + cenario.InserirPublicacao(ato: outroAto));

        (await cenario.ContarAsync(conexao)).Should().Be(2);
    }

    [Fact(DisplayName = "O ato não publica o cálculo de outro processo")]
    public async Task CalculoDeOutroProcesso_Recusado()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);
        CenarioDaPublicacaoDoCalculo outro = await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);

        (await RecusaAsync(conexao, cenario.InserirPublicacao(calculo: outro.Calculo))).ConstraintName.Should().Be("fk_publicacoes_do_calculo_calculo");
    }

    [Fact(DisplayName = "O cálculo não é publicado por ato de outro processo")]
    public async Task AtoDeOutroProcesso_Recusado()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);
        CenarioDaPublicacaoDoCalculo outro = await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);

        (await RecusaAsync(conexao, cenario.InserirPublicacao(ato: outro.Ato))).ConstraintName.Should().Be("fk_publicacoes_do_calculo_ato");
    }

    [Theory(DisplayName = "O ato e o cálculo publicados não são apagados")]
    [InlineData("atos_do_processo", "fk_publicacoes_do_calculo_ato")]
    [InlineData("calculos_da_classificacao", "fk_publicacoes_do_calculo_calculo")]
    public async Task AtoOuCalculoPublicado_NaoSeApaga(string tabela, string restricao)
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        CenarioDaPublicacaoDoCalculo cenario = await PublicadoAsync(conexao);

        (await RecusaAsync(conexao, $"DELETE FROM selecao.{tabela} WHERE processo_seletivo_id = '{cenario.Processo}'")).ConstraintName.Should().Be(restricao);
    }

    private static async Task<CenarioDaPublicacaoDoCalculo> PublicadoAsync(NpgsqlConnection conexao)
    {
        CenarioDaPublicacaoDoCalculo cenario = await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);
        await CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, cenario.InserirPublicacao());

        return cenario;
    }

    private static async Task<PostgresException> RecusaAsync(NpgsqlConnection conexao, string comando) =>
        (await FluentActions.Awaiting(() => CenarioDasPublicacoesComContexto.ExecutarAsync(conexao, comando)).Should().ThrowAsync<PostgresException>()).Which;
}
