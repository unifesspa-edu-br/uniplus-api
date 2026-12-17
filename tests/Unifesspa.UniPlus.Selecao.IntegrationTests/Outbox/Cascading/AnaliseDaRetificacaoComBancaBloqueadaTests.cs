namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Npgsql;

[Collection(CascadingCollection.Name)]
public sealed class AnaliseDaRetificacaoComBancaBloqueadaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_RetiradaDeBancaBloqueada_ConcluiSemEsperar()
    {
        (HttpClient cliente, Guid processo, _) = await RetificacaoDeProcessoPublicadoDeTeste.PublicadoAsync(
            fixture, nameof(Analisar_RetiradaDeBancaBloqueada_ConcluiSemEsperar));
        using (cliente)
        {
            (JsonObject documento, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            await ConferirAnaliseAsync(cliente, processo, documento, etag);
        }
    }

    private async Task ConferirAnaliseAsync(HttpClient cliente, Guid processo, JsonObject documento, string etag)
    {
        Guid banca = RetirarBanca(documento);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlTransaction transacao = await conexao.BeginTransactionAsync();
        await BloquearBancaAsync(conexao, transacao, banca);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, documento, etag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido).WaitAsync(TimeSpan.FromSeconds(5));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        JsonNode.Parse(corpo)!["partesAlteradas"]!.AsArray()
            .Select(parte => parte!["nome"]!.GetValue<string>()).Should().Contain("Cronograma");
    }

    private static Guid RetirarBanca(JsonObject documento)
    {
        JsonArray fases = documento["cronograma"]!["fases"]!.AsArray();
        JsonArray bancas = fases.Select(fase => fase!["bancasRequeridas"]!.AsArray()).First(lista => lista.Count > 0);
        JsonNode banca = bancas[0]!;
        Guid identificador = banca["id"]!.GetValue<Guid>();
        bancas.Remove(banca);
        return identificador;
    }

    private static async Task BloquearBancaAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao, Guid banca)
    {
        await using NpgsqlCommand comando = new("SELECT 1 FROM selecao.bancas WHERE id = @banca FOR UPDATE", conexao, transacao);
        comando.Parameters.AddWithValue("banca", banca);
        (await comando.ExecuteScalarAsync()).Should().NotBeNull();
    }
}
