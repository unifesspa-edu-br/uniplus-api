namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas.AgendaDasBancasNoBancoDeTeste;

/// <summary>O que o banco recusa no motivo da remarcação mesmo sem o código da aplicação.</summary>
public sealed class MotivoDaRemarcacaoRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const int AcimaDoLimite = 2801;

    [Fact]
    public async Task Inserir_MotivoNaPrimeiraParticipacao_Recusa()
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessao, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid semSessao = (await cenario.LerAsync(await cenario.NovaPessoaAsync())).Single().AvaliacaoId;

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessao, semSessao, anterior: null, [1]), "ck_participantes_da_sessao_motivo");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(AcimaDoLimite)]
    public async Task Inserir_MotivoForaDoTamanhoNaParticipacao_Recusa(int bytes)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessao, ParticipantePedido[] pessoas) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());
        Guid avaliacao = (await cenario.LerAsync(pessoas[0])).Single().AvaliacaoId;

        await ConferirRecusaAsync(() => ParticiparAsync(cenario, sessao, avaliacao, pessoas[0].ParticipacaoAnteriorId, new byte[bytes]),
            "ck_participantes_da_sessao_motivo_cifra");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(AcimaDoLimite)]
    public async Task Inserir_MotivoForaDoTamanhoNaAlteracao_Recusa(int bytes)
    {
        await using AgendaDasBancasNoBancoDeTeste cenario = await CriarAsync(fixture);
        (Guid sessao, _) = await cenario.AgendarAsync(Presencial, await cenario.NovaPessoaAsync());

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.alteracoes_da_sessao
                (id, sessao_id, numero, inicio_anterior, termino_anterior, motivo_da_remarcacao_cifrado, alterada_em)
            VALUES ({Guid.CreateVersion7()}, {sessao}, 1, {DateTimeOffset.UtcNow}, {DateTimeOffset.UtcNow.AddHours(1)}, {new byte[bytes]},
                {DateTimeOffset.UtcNow})
            """), "ck_alteracoes_da_sessao_motivo_cifra");
    }

    private static Task<int> ParticiparAsync(
        AgendaDasBancasNoBancoDeTeste cenario, Guid sessaoId, Guid avaliacaoId, Guid? anterior, byte[] motivo) =>
        cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.participantes_da_sessao
                (id, sessao_id, avaliacao_id, participacao_anterior_id, motivo_da_remarcacao_cifrado,
                 incluida_por_emissor, incluida_por_conta_id, incluida_em)
            VALUES ({Guid.CreateVersion7()}, {sessaoId}, {avaliacaoId}, {anterior}::uuid, {motivo}, 'emissor', 'quem-agenda',
                {DateTimeOffset.UtcNow})
            """);

    private static async Task ConferirRecusaAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
