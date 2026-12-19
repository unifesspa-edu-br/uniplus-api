namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.LotesDoEnemDeTeste;

[Trait("Category", "Integration")]
public sealed class ProtecaoDasTabelasDoConflitoDoRetornoDoInepTests(InscricaoDbFixture fixture) : IClassFixture<InscricaoDbFixture>
{
    [Theory]
    [InlineData("linhas_do_conflito_do_retorno", "UPDATE")]
    [InlineData("linhas_do_conflito_do_retorno", "DELETE")]
    [InlineData("linhas_do_conflito_do_retorno", "TRUNCATE")]
    [InlineData("avaliacoes_do_conflito", "UPDATE")]
    [InlineData("avaliacoes_do_conflito", "DELETE")]
    [InlineData("avaliacoes_do_conflito", "TRUNCATE")]
    [InlineData("notas_da_linha_do_conflito", "UPDATE")]
    [InlineData("notas_da_linha_do_conflito", "DELETE")]
    [InlineData("notas_da_linha_do_conflito", "TRUNCATE")]
    [InlineData("decisoes_do_conflito_do_inep", "UPDATE")]
    [InlineData("decisoes_do_conflito_do_inep", "DELETE")]
    [InlineData("decisoes_do_conflito_do_inep", "TRUNCATE")]
    public async Task AlterarTabela_OperacaoProibida_RecusaEMantemLinhas(string tabela, string operacao)
    {
        await SemearAsync();
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        foreach (string nome in new[] { "linhas_do_conflito_do_retorno", "avaliacoes_do_conflito", "notas_da_linha_do_conflito", "decisoes_do_conflito_do_inep" })
            (await ContarAsync(conexao, nome)).Should().BeGreaterThan(0);
        long antes = await ContarAsync(conexao, tabela);
        await using NpgsqlCommand comando = new(Comando(tabela, operacao), conexao);
        Func<Task> executar = async () => await comando.ExecuteNonQueryAsync();
        PostgresException erro = (await executar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.TableName.Should().Be(tabela);
        (await ContarAsync(conexao, tabela)).Should().Be(antes);
    }

    private async Task SemearAsync()
    {
        Escopo escopo = await NovoEscopoAsync(fixture);
        Guid inscricao = await InscreverAsync(fixture, escopo, PersonasDeTeste.Candidatas[0]);
        LoteDeNotasDoEnem lote = NovoLote(escopo, new([], [], [new(inscricao, LinhasEmConflito(2, 3))]), Hash, DateTimeOffset.UtcNow);
        await SalvarAsync(fixture, lote);
        LinhaDoConflitoDoRetorno linha = lote.Ocorrencias.Single().LinhasDoConflito.First();
        AvaliacaoDoConflito avaliacao = AvaliacaoDoConflito.Criar(linha.Id, linha.OcorrenciaId,
            new(inscricao, linha.NumeroDaLinha, Guid.CreateVersion7(), "GERAL", new(600m, 1m)));
        DecisaoDoConflitoDoInep decisao = DecisaoDoConflitoDoInep.Registrar(avaliacao, escopo.VersaoId, Guid.CreateVersion7(),
            TextoSensivelCifrado.Reidratar([1, 2, 3]), new("conta-ficticia", null, DateTimeOffset.UtcNow), null).Value
            ?? throw new InvalidOperationException("Decisão inválida.");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(avaliacao);
        contexto.Add(decisao);
        await contexto.SaveChangesAsync();
    }

    private static string Comando(string tabela, string operacao) => operacao switch
    {
        "UPDATE" => $"UPDATE selecao.{tabela} SET id = id",
        "DELETE" => $"DELETE FROM selecao.{tabela}",
        "TRUNCATE" => $"TRUNCATE selecao.{tabela} CASCADE",
        _ => throw new ArgumentOutOfRangeException(nameof(operacao)),
    };

    private static async Task<long> ContarAsync(NpgsqlConnection conexao, string tabela)
    {
        await using NpgsqlCommand comando = new($"SELECT count(*) FROM selecao.{tabela}", conexao);
        return (long)(await comando.ExecuteScalarAsync() ?? throw new InvalidOperationException("Contagem ausente."));
    }
}
