namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtosDaBanca;

using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

/// <summary>A repetição de cada ato da banca que grava, pela API, e o que cada pedido registra sobre o acesso.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RepeticaoDosAtosDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Repetida = "Idempotency-Replayed";

    // Sem o escape dos acentos, o texto da banca apareceria no registro como foi escrito.
    private static readonly JsonSerializerOptions ComAcentos = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static TheoryData<AtoQueGrava> Atos => [.. Enum.GetValues<AtoQueGrava>()];

    public static TheoryData<AtoQueGrava, PerdaDoAcesso> AtosEPerdas => PerdaDoAcessoDeTeste.ComCadaPerda<AtoQueGrava>();

    [Theory]
    [MemberData(nameof(Atos))]
    public async Task Repetir_ComAMesmaChave_DevolveAMesmaRespostaEGravaUmaVez(AtoQueGrava qual)
    {
        await using AtoDaBancaDeTeste ato = await AtoDaBancaDeTeste.PrepararAsync(fixture, qual);
        string? etag = await ato.ETagAsync();
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await ato.EnviarAsync(etag, chave);
        using HttpResponseMessage segunda = await ato.EnviarAsync(etag, chave);

        await ConferirRepeticaoAsync(primeira, segunda);
        (await ato.GravadosAsync()).Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Atos))]
    public async Task Praticar_OMesmoAtoComChaveNova_RecusaERegistraOAcesso(AtoQueGrava qual)
    {
        await using AtoDaBancaDeTeste ato = await AtoDaBancaDeTeste.PrepararAsync(fixture, qual);
        await PraticarAsync(ato, await ato.ETagAsync(), Guid.NewGuid().ToString());
        string? vigente = await ato.ETagAsync();
        int anteriores = Registros(ato).Length;

        using HttpResponseMessage recusado = await ato.EnviarAsync(vigente, Guid.NewGuid().ToString());

        await ConferirRecusaAsync(recusado, HttpStatusCode.Conflict, ato.CodigoDaRepeticao);
        RegistroDecisaoAcesso[] registros = Registros(ato)[anteriores..];
        registros.Should().OnlyContain(r => r.Permitido).And.Contain(r => r.InscricaoId == ato.InscricaoId);
        JsonSerializer.Serialize(Registros(ato), ComAcentos).Should().NotContain(ato.Texto);
        (await ato.GravadosAsync()).Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(AtosEPerdas))]
    public async Task Repetir_DepoisDePerderOAcesso_RecusaSemARespostaAnteriorERegistraARecusa(AtoQueGrava qual, PerdaDoAcesso perda)
    {
        await using AtoDaBancaDeTeste ato = await AtoDaBancaDeTeste.PrepararAsync(fixture, qual);
        string? etag = await ato.ETagAsync();
        string chave = Guid.NewGuid().ToString();
        await PraticarAsync(ato, etag, chave);
        await perda.AplicarAsync(fixture, ato.Quem);

        await ConferirPedidoSemAcessoAsync(ato, etag, chave, perda.Recusa());
        await ConferirPedidoSemAcessoAsync(ato, etag, Guid.NewGuid().ToString(), perda.Recusa());

        (await ato.GravadosAsync()).Should().Be(1);
    }

    private async Task ConferirPedidoSemAcessoAsync(AtoDaBancaDeTeste ato, string? etag, string chave, HttpStatusCode recusa)
    {
        int anteriores = Registros(ato).Length;

        using HttpResponseMessage resposta = await ato.EnviarAsync(etag, chave);

        resposta.StatusCode.Should().Be(recusa, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.Contains(Repetida).Should().BeFalse();
        Registros(ato)[anteriores..].Should().ContainSingle().Which.Permitido.Should().BeFalse();
    }

    private RegistroDecisaoAcesso[] Registros(AtoDaBancaDeTeste ato) =>
        [.. new DecisoesDeAcessoRegistradas(fixture).DoAtor(ato.Quem.Pessoa.Conta)];

    private static async Task PraticarAsync(AtoDaBancaDeTeste ato, string? etag, string chave)
    {
        using HttpResponseMessage resposta = await ato.EnviarAsync(etag, chave);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRepeticaoAsync(HttpResponseMessage primeira, HttpResponseMessage segunda)
    {
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.Created, await segunda.Content.ReadAsStringAsync());
        segunda.Headers.Contains(Repetida).Should().BeTrue();
        segunda.Headers.CacheControl!.NoStore.Should().BeTrue();
        segunda.Headers.CacheControl.Should().Be(primeira.Headers.CacheControl);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode situacao, string codigo)
    {
        resposta.StatusCode.Should().Be(situacao, await resposta.Content.ReadAsStringAsync());
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be(codigo);
    }
}
