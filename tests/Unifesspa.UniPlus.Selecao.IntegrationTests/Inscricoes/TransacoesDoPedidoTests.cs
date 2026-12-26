namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class TransacoesDoPedidoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A contagem encontra a transação aberta e deixa de encontrá-la depois do encerramento")]
    public async Task AbertasAsync_TransacaoEncerrada_DeixaDeContar()
    {
        string cadeia = fixture.Factory.Services.GetRequiredService<IConfiguration>().GetConnectionString("UniPlusDb")!;
        TransacoesDoPedido transacoes = new(new HttpContextAccessor(), cadeia, "/consulta-de-vinculo");
        NpgsqlConnectionStringBuilder configuracao = new(cadeia) { Pooling = false, ApplicationName = transacoes.Nome };
        await using NpgsqlConnection conexao = new(configuracao.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await using NpgsqlCommand comando = new("SELECT @valor", conexao, transacao);
        comando.Parameters.AddWithValue("valor", 1);
        await comando.ExecuteNonQueryAsync();
        (await transacoes.AbertasAsync()).Should().Be(1);
        await transacao.RollbackAsync();
        (await transacoes.AbertasAsync()).Should().Be(0);
    }
}
