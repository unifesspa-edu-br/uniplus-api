namespace Unifesspa.UniPlus.Autorizacao.IntegrationTests.Pedidos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Autorizacao.IntegrationTests.Paginacao;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

/// <summary>
/// O banco não aceita pedido de concessão sem o e-mail de quem pediu: a violação de coluna obrigatória (SQLSTATE 23502) chega
/// com o nome da coluna. A tentativa roda numa transação desfeita ao fim, e o pedido semeado é apagado ao final de cada teste.
/// </summary>
[Collection(AutorizacaoEndpointCollection.Name)]
public sealed class EmailDoSolicitanteNoBancoTests : IAsyncLifetime
{
    private const string Solicitante = "marina.sousa";
    private const string ViolacaoDeColunaObrigatoria = "23502";

    private readonly ApoioDosCursoresDeAutorizacao _apoio;

    public EmailDoSolicitanteNoBancoTests(AutorizacaoEndpointFixture fixture) => _apoio = new ApoioDosCursoresDeAutorizacao(fixture);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _apoio.RemoverSemeadosAsync();

    [Fact(DisplayName = "O banco recusa apagar o e-mail do solicitante de um pedido já gravado")]
    public async Task PedidoGravado_SemEmailDoSolicitante_ViolaAColunaObrigatoria()
    {
        await _apoio.SemearPedidosParaSiMesmaAsync(Solicitante, 1);
        await using AsyncServiceScope escopo = _apoio.Servicos.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await using IDbContextTransaction transacao = await db.Database.BeginTransactionAsync();

        Func<Task> apagar = () => db.Database.ExecuteSqlRawAsync(
            "UPDATE autorizacao.pedidos_de_concessao SET solicitante_email = NULL WHERE solicitante_conta_id = {0}", Solicitante);

        PostgresException erro = (await apagar.Should().ThrowAsync<PostgresException>()).Which;
        erro.SqlState.Should().Be(ViolacaoDeColunaObrigatoria);
        erro.ColumnName.Should().Be("solicitante_email");
    }
}
