namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

/// <summary>O que o banco recusa nos registros de presença mesmo sem o código da aplicação.</summary>
public sealed class PresencasRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData("UPDATE selecao.presencas_na_sessao SET registrada_em = registrada_em WHERE participacao_id = {0}")]
    [InlineData("DELETE FROM selecao.presencas_na_sessao WHERE participacao_id = {0}")]
    [InlineData("TRUNCATE selecao.presencas_na_sessao CASCADE")]
    public async Task Alterar_RegistroGravado_Recusa(string sql)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);
        (await InserirAsync(cenario, participacao, 1)).Should().Be(1);

        (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql, participacao)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Inserir_MesmoNumeroDuasVezes_RecusaOSegundo()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);
        await InserirAsync(cenario, participacao, 1);

        await ConferirRecusaAsync(() => InserirAsync(cenario, participacao, 1), "ux_presencas_na_sessao_numero");
        (await InserirAsync(cenario, participacao, 2, [1, 2, 3])).Should().Be(1);
    }

    [Theory]
    [InlineData(0, 0, false, "ck_presencas_na_sessao_numeros")]
    [InlineData(1, -1, false, "ck_presencas_na_sessao_numeros")]
    [InlineData(1, 0, true, "ck_presencas_na_sessao_justificativa")]
    public async Task Inserir_RegistroInvalido_Recusa(int numero, int remarcacao, bool comJustificativa, string restricao)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);

        await ConferirRecusaAsync(() => InserirAsync(cenario, participacao, numero,
            comJustificativa ? [1, 2, 3] : null, remarcacao), restricao);
    }

    [Fact]
    public async Task Inserir_ParticipacaoInexistente_RecusaPeloVinculo()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);

        await ConferirRecusaAsync(() => InserirAsync(cenario, Guid.CreateVersion7(), 1), "fk_presencas_na_sessao_participacao");
    }

    private static async Task<Guid> NovaParticipacaoAsync(AgendaDasBancasNoBancoDeTeste cenario)
    {
        (_, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        return pessoas[0].ParticipacaoAnteriorId!.Value;
    }

    private static Task<int> InserirAsync(AgendaDasBancasNoBancoDeTeste cenario, Guid participacaoId, int numero,
        byte[]? justificativa = null, int numeroDaRemarcacao = 0) =>
        cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.presencas_na_sessao
                (id, participacao_id, numero, numero_da_remarcacao, situacao_cifrada, situacao_hmac, justificativa_cifrada,
                 registrada_por_emissor, registrada_por_conta_id, registrada_em)
            VALUES ({Guid.CreateVersion7()}, {participacaoId}, {numero}, {numeroDaRemarcacao}, {new byte[] { 1, 2, 3 }}, {new byte[] { 4, 5, 6 }}, {justificativa}::bytea,
                'emissor', 'quem-registra', {DateTimeOffset.UtcNow})
            """);

    private static async Task ConferirRecusaAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
