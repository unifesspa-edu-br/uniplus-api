namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes.ChamadasDeAssinantes;

/// <summary>
/// As escritas sobre um cadastro existente conferem o <c>If-Match</c> depois da permissão na unidade: ausente é 428,
/// fora do formato de uma única revisão forte é 400, e o campo informado como nulo no PATCH é recusado na fronteira.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class PrecondicaoDasEscritasDeAssinantesEndpointTests : IAsyncLifetime
{
    private const string Prefixo = "uniplus.configuracao.cadastro_de_assinantes.";

    private readonly ConfiguracaoEndpointFixture _fixture;
    private readonly Guid _unidade = Guid.NewGuid();
    private readonly Guid _id = Guid.NewGuid();

    public PrecondicaoDasEscritasDeAssinantesEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    public static TheoryData<string> Escritas => ["alterar", "transferir", "desativar", "reativar", "reenviar", "remover"];

    public static TheoryData<string> IfMatchForaDoFormato =>
    [
        "W/\"1\"",
        "1",
        "*",
        "\"1\", \"2\"",
        "\"a\"",
        "\"-1\"",
        "\"1.5\"",
        "\"\"",
        "\"1\",",
        ",\"1\"",
        "\"1\",,\"2\"",
        "\" 1\"",
        "\"+1\"",
    ];

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Conta);
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, _unidade);
    }

    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Conta);

    [Theory(DisplayName = "Escrita sem If-Match responde 428 com o código da precondição requerida")]
    [MemberData(nameof(Escritas))]
    public async Task SemIfMatch_428(string escrita)
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(PedidoDa(escrita, ifMatch: null));

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
        (await ProblemaAsync(resposta)).GetProperty("code").GetString().Should().Be(Prefixo + "precondicao_requerida");
    }

    [Theory(DisplayName = "If-Match fora do formato de uma única revisão forte responde 400 com o código da precondição malformada")]
    [MemberData(nameof(IfMatchForaDoFormato))]
    public async Task IfMatchMalformado_400(string ifMatch)
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(PedidoDa("desativar", ifMatch));

        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ProblemaAsync(resposta)).GetProperty("code").GetString().Should().Be(Prefixo + "precondicao_malformada");
    }

    [Theory(DisplayName = "A revisão forte única passa da fronteira, e o cadastro que não existe responde 404")]
    [MemberData(nameof(Escritas))]
    public async Task RevisaoValida_ChegaAoCadastro_404(string escrita)
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(PedidoDa(escrita, RevisaoValida));

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Theory(DisplayName = "PATCH com campo informado como nulo é recusado em 422, apontando o campo")]
    [InlineData("nome")]
    [InlineData("email")]
    [InlineData("telefone")]
    public async Task Patch_NuloInformado_422(string campo)
    {
        Dictionary<string, string?> corpo = new() { [campo] = null };

        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(new(HttpMethod.Patch, Item, corpo, RevisaoValida));

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await ProblemaAsync(resposta);
        problema.GetProperty("code").GetString().Should().Be(Prefixo + "campo_nao_aceita_nulo");
        problema.GetProperty("errors").EnumerateArray().Select(erro => erro.GetProperty("field").GetString()).Should().Contain(campo);
    }

    [Fact(DisplayName = "PATCH com os campos omitidos passa da fronteira: o campo omitido conserva o valor, e não é recusado")]
    public async Task Patch_Omitido_NaoERecusado()
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(new(HttpMethod.Patch, Item, new { nome = "Outro Nome" }, RevisaoValida));

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Fact(DisplayName = "PATCH sem If-Match e com nulo informado responde 428: a precondição vale antes da recusa do nulo")]
    public async Task Patch_SemIfMatchComNulo_428()
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(new(HttpMethod.Patch, Item, new Dictionary<string, string?> { ["email"] = null }));

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionRequired);
    }

    private string Item => $"{Colecao(_unidade)}/{_id}";

    private async Task<HttpResponseMessage> EnviarComoLeandroAsync(PedidoDeAssinantes pedido)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        return await ChamadasDeAssinantes.EnviarAsync(client, Conta, pedido);
    }

    private PedidoDeAssinantes PedidoDa(string escrita, string? ifMatch) => escrita switch
    {
        "alterar" => new(HttpMethod.Patch, Item, new { nome = "Outro Nome" }, ifMatch),
        "transferir" => new(HttpMethod.Post, $"{Item}/transferencia", new { unidadeDeDestinoId = Guid.NewGuid() }, ifMatch),
        "desativar" => new(HttpMethod.Post, $"{Item}/desativacao", null, ifMatch),
        "reativar" => new(HttpMethod.Post, $"{Item}/reativacao", null, ifMatch),
        "reenviar" => new(HttpMethod.Post, $"{Item}/reenvio-do-convite", null, ifMatch),
        "remover" => new(HttpMethod.Delete, Item, null, ifMatch),
        _ => throw new ArgumentOutOfRangeException(nameof(escrita), escrita, "Escrita desconhecida."),
    };
}
