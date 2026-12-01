namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class DataDeReferenciaDaRespostaTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "A resposta informada não aceita data de referência")]
    public async Task RespostaInformada_ComDataDeReferencia_BancoRecusa()
    {
        Guid inscricaoId = await GravarRespostasAsync();
        Func<Task> alterar = () => DefinirDataAsync(inscricaoId, "INFORMADA");

        PostgresException erro = (await alterar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.Should().Be("ck_respostas_da_inscricao_data_de_referencia");
    }

    [Fact(DisplayName = "A resposta calculada aceita data de referência")]
    public async Task RespostaCalculada_ComDataDeReferencia_BancoAceita()
    {
        Guid inscricaoId = await GravarRespostasAsync();

        (await DefinirDataAsync(inscricaoId, "CALCULADA")).Should().Be(1);
    }

    private async Task<Guid> GravarRespostasAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        ConteudoDoEnvio conteudo = new()
        {
            Respostas = Respostas(("NOME_SOCIAL", "Ariel")),
            Derivados = Respostas(("FAIXA_ETARIA", 25)),
        };
        Enviar(inscricao, "000321", conteudo).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        return inscricao.Id;
    }

    private async Task<int> DefinirDataAsync(Guid inscricaoId, string origem)
    {
        await using NpgsqlConnection conexao = await _cenario.AbrirConexaoAsync();
        await using NpgsqlCommand comando = new("""
            UPDATE selecao.respostas_da_inscricao SET data_de_referencia = DATE '2026-01-01'
            WHERE inscricao_id = @id AND origem = @origem
            """, conexao);
        comando.Parameters.AddWithValue("id", inscricaoId);
        comando.Parameters.AddWithValue("origem", origem);
        return await comando.ExecuteNonQueryAsync();
    }
}
