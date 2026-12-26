namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

/// <summary>O que o banco recusa nos registros de presença mesmo sem o código da aplicação.</summary>
public sealed class PresencasRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly Guid Motivo = Guid.CreateVersion7();

    [Theory]
    [InlineData("UPDATE selecao.presencas_na_sessao SET registrada_em = registrada_em WHERE participacao_id = {0}")]
    [InlineData("DELETE FROM selecao.presencas_na_sessao WHERE participacao_id = {0}")]
    [InlineData("TRUNCATE selecao.presencas_na_sessao")]
    public async Task Alterar_RegistroGravado_Recusa(string sql)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);
        (await InserirAsync(cenario, participacao, 1, "PRESENTE", null)).Should().Be(1);

        (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql, participacao)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Inserir_MesmoNumeroDuasVezes_RecusaOSegundo()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);
        await InserirAsync(cenario, participacao, 1, "PRESENTE", null);

        await ConferirRecusaAsync(() => InserirAsync(cenario, participacao, 1, "FALTA", Motivo), "ux_presencas_na_sessao_numero");
        (await InserirAsync(cenario, participacao, 2, "FALTA", Motivo, [1, 2, 3])).Should().Be(1);
    }

    [Theory(DisplayName = "A situação desconhecida, o motivo fora da falta, os números e a justificativa no primeiro registro são recusados")]
    [InlineData("OUTRA", false, 1, 0, false, "ck_presencas_na_sessao_situacao")]
    [InlineData("FALTA", false, 1, 0, false, "ck_presencas_na_sessao_motivo")]
    [InlineData("PRESENTE", true, 1, 0, false, "ck_presencas_na_sessao_motivo")]
    [InlineData("PRESENTE", false, 0, 0, false, "ck_presencas_na_sessao_numeros")]
    [InlineData("PRESENTE", false, 1, -1, false, "ck_presencas_na_sessao_numeros")]
    [InlineData("PRESENTE", false, 1, 0, true, "ck_presencas_na_sessao_justificativa")]
    public async Task Inserir_RegistroInvalido_Recusa(
        string situacao, bool comMotivo, int numero, int alteracao, bool comJustificativa, string restricao)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid participacao = await NovaParticipacaoAsync(cenario);

        await ConferirRecusaAsync(() => InserirAsync(cenario, participacao, numero, situacao, comMotivo ? Motivo : null,
            comJustificativa ? [1, 2, 3] : null, alteracao), restricao);
    }

    [Fact]
    public async Task Inserir_ParticipacaoInexistente_RecusaPeloVinculo()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);

        await ConferirRecusaAsync(() => InserirAsync(cenario, Guid.CreateVersion7(), 1, "PRESENTE", null), "fk_presencas_na_sessao_participacao");
    }

    private static async Task<Guid> NovaParticipacaoAsync(AgendaDasBancasNoBancoDeTeste cenario)
    {
        (_, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        return pessoas[0].ParticipacaoAnteriorId!.Value;
    }

    private static Task<int> InserirAsync(AgendaDasBancasNoBancoDeTeste cenario, Guid participacaoId, int numero, string situacao,
        Guid? motivoId, byte[]? justificativa = null, int numeroDaAlteracao = 0) =>
        cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.presencas_na_sessao
                (id, participacao_id, numero, numero_da_alteracao, situacao, motivo_id, justificativa_cifrada,
                 registrada_por_emissor, registrada_por_conta_id, registrada_em)
            VALUES ({Guid.CreateVersion7()}, {participacaoId}, {numero}, {numeroDaAlteracao}, {situacao}, {motivoId}::uuid, {justificativa}::bytea,
                'emissor', 'quem-registra', {DateTimeOffset.UtcNow})
            """);

    private static async Task ConferirRecusaAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
