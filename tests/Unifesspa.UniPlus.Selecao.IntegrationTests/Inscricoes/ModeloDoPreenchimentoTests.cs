namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ModeloDoPreenchimentoTests(InscricaoDbFixture fixture)
{
    [Fact(DisplayName = "O modelo da inscrição não tem mudança pendente em relação à migration")]
    public void Modelo_MigrationAtual_NaoTemMudancaPendente()
    {
        using UniPlusDbContext contexto = fixture.CreateDbContext();

        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact(DisplayName = "A tabela de arquivos não tem a coluna constou de envio")]
    public async Task Arquivos_ColunaConstouDeEnvio_NaoExiste()
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema = 'selecao' AND table_name = 'arquivos_da_apresentacao'
              AND column_name = 'constou_de_envio'
            """, conexao);

        (await comando.ExecuteScalarAsync()).Should().Be(0L);
    }
}
