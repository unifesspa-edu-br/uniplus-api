namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

public sealed class JulgamentosDoDefinitivoTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Fact(DisplayName = "O definitivo sem chamada aceita julgamento decidido sem chamada")]
    public async Task Incluir_SemChamada_Grava()
    {
        DadosDoDefinitivo dados = await CriarSemChamadaAsync(true);
        await dados.Cenario.ExecutarAsync(dados.InserirSemChamada());
    }

    [Theory(DisplayName = "Sem chamada o ato precisa ser definitivo e pertencer ao processo")]
    [InlineData(false, null)]
    [InlineData(true, "ato")]
    public async Task Incluir_SemChamadaEAtoIncorreto_Recusa(bool definitivo, string? incorreto)
    {
        DadosDoDefinitivo dados = await CriarSemChamadaAsync(definitivo);
        PostgresException erro = await RecusaAsync(dados.InserirSemChamada(incorreto));
        erro.ConstraintName.Should().Be("ck_julgamentos_do_definitivo_ato_sem_chamada");
    }

    [Fact(DisplayName = "Sem chamada o ato de outro processo é recusado")]
    public async Task Incluir_SemChamadaEAtoDeOutroProcesso_Recusa()
    {
        DadosDoDefinitivo dados = await CriarSemChamadaAsync(true);
        DadosDoDefinitivo outro = await CriarSemChamadaAsync(true);
        PostgresException erro = await RecusaAsync((dados with { Ato = outro.Ato }).InserirSemChamada());
        erro.ConstraintName.Should().Be("ck_julgamentos_do_definitivo_ato_sem_chamada");
    }

    [Fact(DisplayName = "O julgamento com chamada não compõe definitivo sem chamada")]
    public async Task Incluir_SemChamadaEJulgamentoComChamada_Recusa()
    {
        DadosDoDefinitivo dados = await CriarAsync(true, false);
        PostgresException erro = await RecusaAsync(dados.InserirSemChamada());
        erro.ConstraintName.Should().Be("ck_julgamentos_do_definitivo_decisao_chamada");
    }

    [Theory(DisplayName = "O julgamento precisa ter decisão e pertencer à chamada")]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task Incluir_SemDecisaoOuDeOutraChamada_Recusa(bool decidido, bool outraChamada)
    {
        DadosDoDefinitivo dados = await CriarAsync(decidido, outraChamada);
        PostgresException erro = await RecusaAsync(dados.Inserir());
        erro.ConstraintName.Should().Be("ck_julgamentos_do_definitivo_decisao_chamada");
    }

    [Theory(DisplayName = "As chaves recusam publicação ou julgamento de outro contexto")]
    [InlineData("ato", "fk_julgamentos_do_definitivo_publicacao")]
    [InlineData("processo", "fk_julgamentos_do_definitivo_julgamento")]
    [InlineData("inscricao", "fk_julgamentos_do_definitivo_julgamento")]
    [InlineData("julgamento", "fk_julgamentos_do_definitivo_julgamento")]
    [InlineData("papel", "fk_julgamentos_do_definitivo_publicacao")]
    public async Task Incluir_ComReferenciaIncorreta_Recusa(string campo, string restricao)
    {
        DadosDoDefinitivo dados = await CriarAsync(true, false, campo == "papel");
        PostgresException erro = await RecusaAsync(dados.Inserir(campo));
        erro.ConstraintName.Should().Be(restricao);
    }

    [Fact(DisplayName = "O mesmo julgamento não se repete na publicação")]
    public async Task Incluir_JulgamentoRepetido_Recusa()
    {
        DadosDoDefinitivo dados = await CriarAsync(true, false);
        await dados.Cenario.ExecutarAsync(dados.Inserir());
        PostgresException erro = await RecusaAsync(dados.Inserir());
        erro.ConstraintName.Should().Be("ux_julgamentos_do_definitivo_ato_julgamento");
    }

    [Fact(DisplayName = "Sem chamada o mesmo julgamento não se repete no definitivo")]
    public async Task Incluir_SemChamadaEJulgamentoRepetido_Recusa()
    {
        DadosDoDefinitivo dados = await CriarSemChamadaAsync(true);
        await dados.Cenario.ExecutarAsync(dados.InserirSemChamada());
        PostgresException erro = await RecusaAsync(dados.InserirSemChamada());
        erro.ConstraintName.Should().Be("ux_julgamentos_do_definitivo_ato_julgamento");
    }

    [Theory(DisplayName = "O registro não aceita alteração, exclusão ou esvaziamento")]
    [InlineData("UPDATE selecao.julgamentos_do_definitivo SET id = id")]
    [InlineData("DELETE FROM selecao.julgamentos_do_definitivo")]
    [InlineData("TRUNCATE selecao.julgamentos_do_definitivo")]
    public async Task Alterar_RegistroExistente_Recusa(string sql)
    {
        DadosDoDefinitivo dados = await CriarAsync(true, false);
        await dados.Cenario.ExecutarAsync(dados.Inserir());
        PostgresException erro = await RecusaAsync(sql);
        (erro.SqlState, erro.TableName).Should().Be(("23514", "julgamentos_do_definitivo"));
    }

    private async Task<DadosDoDefinitivo> CriarAsync(bool decidido, bool outraChamada, bool preliminar = false)
    {
        Guid chamada = Guid.CreateVersion7();
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(
            fixture, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Favoravel, chamada);
        Guid julgamento = decidido ? await cenario.AbrirEDecidirAsync() : await cenario.AbrirAsync();
        DadosDoDefinitivo dados = new(cenario, Guid.CreateVersion7(), outraChamada ? Guid.CreateVersion7() : chamada, julgamento);
        await cenario.ExecutarAsync(dados.Publicar(preliminar));
        return dados;
    }

    private async Task<DadosDoDefinitivo> CriarSemChamadaAsync(bool definitivo)
    {
        CenarioDoJulgamentoEmCurso cenario = await CenarioDoJulgamentoEmCurso.CriarAsync(
            fixture, TipoMotivoDeDecisao.AnaliseDocumental, SentidoDoMotivo.Favoravel);
        Guid julgamento = await cenario.AbrirEDecidirAsync();
        DadosDoDefinitivo dados = new(cenario, Guid.CreateVersion7(), Guid.Empty, julgamento);
        await cenario.ExecutarAsync(dados.PublicarSemChamada(definitivo));
        return dados;
    }

    private async Task<PostgresException> RecusaAsync(string sql)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new(sql + "; SET CONSTRAINTS ALL IMMEDIATE", conexao, transacao);
        return (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which;
    }
}
