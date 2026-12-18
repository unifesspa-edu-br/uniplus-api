namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.Parecer;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
public sealed class DeferimentoDoParecerEndpointTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Decidir_InscricoesComSugestaoFavoravel_GravaDeferimentos(int quantidade)
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        IReadOnlyList<Guid> ids = await c.CriarInscricoesAsync(quantidade);
        string pedido = JsonSerializer.Serialize(new { resultado = "DEFERIDA", motivoId = c.MotivoFavoravelId, inscricaoIds = ids });
        using HttpResponseMessage resposta = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument recibo = JsonDocument.Parse(corpo);
        recibo.RootElement.GetProperty("quantidadeDeDecisoes").GetInt32().Should().Be(quantidade, corpo);
        IReadOnlyList<LinhaDaDecisao> linhas = await c.LerDecisoesAsync();
        linhas.Select(l => l.InscricaoId).Should().BeEquivalentTo(ids);
        linhas.Should().OnlyContain(l => l.Resultado == "DEFERIDA" && l.MotivoId == c.MotivoFavoravelId && l.Autoria == c.Conta);
    }

    [Fact]
    public async Task Decidir_AposIndeferimento_SubstituiDecisaoAnterior()
    {
        await using CenarioDoParecerDaBanca c = await CenarioDoParecerDaBanca.CriarAsync(fixture, CriarContexto);
        Guid id = (await c.CriarInscricoesAsync(1)).Single();
        await PostarEConferirAsync(c, "INDEFERIDA", c.MotivoDesfavoravelId, id);
        await PostarEConferirAsync(c, "DEFERIDA", c.MotivoFavoravelId, id);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("SELECT id, resultado, substitui_id FROM selecao.decisoes_da_homologacao WHERE inscricao_id = @id ORDER BY decidido_em", conexao);
        comando.Parameters.AddWithValue("id", id);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        await ConferirSubstituicaoAsync(leitor);
    }

    private static async Task ConferirSubstituicaoAsync(NpgsqlDataReader leitor)
    {
        (await leitor.ReadAsync()).Should().BeTrue();
        Guid anterior = leitor.GetGuid(0);
        leitor.GetString(1).Should().Be("INDEFERIDA");
        leitor.IsDBNull(2).Should().BeTrue();
        (await leitor.ReadAsync()).Should().BeTrue();
        leitor.GetString(1).Should().Be("DEFERIDA");
        leitor.GetGuid(2).Should().Be(anterior);
        (await leitor.ReadAsync()).Should().BeFalse();
    }

    private static async Task PostarEConferirAsync(CenarioDoParecerDaBanca c, string resultado, Guid motivo, Guid id)
    {
        string pedido = JsonSerializer.Serialize(new { resultado, motivoId = motivo, inscricaoIds = new[] { id } });
        using HttpResponseMessage resposta = await c.PostarAsync(pedido, Guid.NewGuid().ToString());
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
