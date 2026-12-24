namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

/// <summary>O que o banco recusa mesmo sem o código da aplicação.</summary>
public sealed class AgendaDasBancasRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData("UPDATE selecao.participantes_da_sessao SET incluida_em = incluida_em WHERE sessao_id = {0}")]
    [InlineData("DELETE FROM selecao.participantes_da_sessao WHERE sessao_id = {0}")]
    [InlineData("TRUNCATE selecao.participantes_da_sessao CASCADE")]
    [InlineData("UPDATE selecao.alteracoes_da_sessao SET alterada_em = alterada_em WHERE sessao_id = {0}")]
    [InlineData("DELETE FROM selecao.alteracoes_da_sessao WHERE sessao_id = {0}")]
    [InlineData("TRUNCATE selecao.alteracoes_da_sessao CASCADE")]
    public async Task Alterar_HistoricoGravado_Recusa(string sql)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        Guid sessaoId = await ComUmaAlteracaoAsync(cenario);

        (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql, sessaoId)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Suceder_MesmaParticipacaoDuasVezes_RecusaASegunda()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid avaliacaoId = (await cenario.LerAsync(pessoas)).Single().AvaliacaoId;
        (await ParticiparAsync(cenario, sessaoId, avaliacaoId, pessoas[0].ParticipacaoAnteriorId)).Should().Be(1);

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessaoId, avaliacaoId, pessoas[0].ParticipacaoAnteriorId), "ux_participantes_da_sessao_anterior");
    }

    [Fact]
    public async Task Participar_SemCitarAAnterior_RecusaASegundaPrimeiraParticipacao()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid avaliacaoId = (await cenario.LerAsync(pessoas)).Single().AvaliacaoId;

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessaoId, avaliacaoId, null), "ux_participantes_da_sessao_primeira");
    }

    [Fact]
    public async Task Suceder_ParticipacaoDeOutraAvaliacao_RecusaPeloVinculo()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid deOutra = (await cenario.LerAsync(await cenario.NovaPessoaAsync())).Single().AvaliacaoId;

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessaoId, deOutra, pessoas[0].ParticipacaoAnteriorId), "fk_participantes_da_sessao_anterior");
    }

    [Fact]
    public async Task Suceder_AProprioRegistro_Recusa()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid avaliacaoId = (await cenario.LerAsync(await cenario.NovaPessoaAsync())).Single().AvaliacaoId;
        Guid id = Guid.CreateVersion7();

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessaoId, avaliacaoId, id, id), "ck_participantes_da_sessao_anterior");
    }

    [Theory]
    [InlineData("UPDATE selecao.sessoes_da_banca SET termina_em = inicia_em WHERE id = {0}", "ck_sessoes_da_banca_periodo")]
    [InlineData("UPDATE selecao.sessoes_da_banca SET link_da_entrevista_cifrado = '\\x01'::bytea WHERE id = {0}", "ck_sessoes_da_banca_acesso")]
    [InlineData("UPDATE selecao.sessoes_da_banca SET forma = 'VIDEOCONFERENCIA' WHERE id = {0}", "ck_sessoes_da_banca_acesso")]
    [InlineData("UPDATE selecao.sessoes_da_banca SET forma = 'OUTRA', local = NULL WHERE id = {0}", "ck_sessoes_da_banca_forma")]
    [InlineData("UPDATE selecao.sessoes_da_banca SET versao_da_sessao = 0 WHERE id = {0}", "ck_sessoes_da_banca_numeros")]
    public async Task Alterar_SessaoComDadosInvalidos_Recusa(string sql, string restricao)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessaoId, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql, sessaoId), restricao);
    }

    private async Task<Guid> ComUmaAlteracaoAsync(AgendaDasBancasNoBancoDeTeste cenario)
    {
        (Guid sessaoId, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (await new ComandosDaAgendaNaTransacao(transacao, cenario).AlterarAsync(sessaoId, 1, Presencial with { Local = "Sala 4" })).IsSuccess.Should().BeTrue();
        await transacao.ConfirmarAsync();
        return sessaoId;
    }

    private static Task<int> ParticiparAsync(AgendaDasBancasNoBancoDeTeste cenario, Guid sessaoId, Guid avaliacaoId, Guid? anterior, Guid? id = null) =>
        cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.participantes_da_sessao
                (id, sessao_id, avaliacao_id, participacao_anterior_id, incluida_por_emissor, incluida_por_conta_id, incluida_em)
            VALUES ({id ?? Guid.CreateVersion7()}, {sessaoId}, {avaliacaoId}, {anterior}::uuid, 'emissor', 'quem-agenda', {DateTimeOffset.UtcNow})
            """);

    private static async Task ConferirRecusaAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
