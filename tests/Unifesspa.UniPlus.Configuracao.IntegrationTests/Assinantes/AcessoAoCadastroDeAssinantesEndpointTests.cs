namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.Assinantes.ChamadasDeAssinantes;

/// <summary>
/// A permissão de manter assinantes vale na unidade da rota, sem herança: sem ela, em outra unidade ou com outra
/// permissão, cada operação responde o mesmo 404 do cadastro que não existe, antes de interpretar o corpo ou ler o cadastro.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class AcessoAoCadastroDeAssinantesEndpointTests : IAsyncLifetime
{
    private const string OutraPermissao = "selecao:processos:acompanhar";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public AcessoAoCadastroDeAssinantesEndpointTests(ConfiguracaoEndpointFixture fixture) => _fixture = fixture;

    public static TheoryData<string> Operacoes =>
        ["listar", "obter", "contatos", "cadastrar", "alterar", "transferir", "desativar", "reativar", "reenviar", "remover"];

    public static TheoryData<string> OperacoesSobreCadastroExistente =>
        ["obter", "contatos", "alterar", "transferir", "desativar", "reativar", "reenviar", "remover"];

    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Conta);

    public Task DisposeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, Conta);

    [Theory(DisplayName = "Sem concessão, cada operação responde o 404 de cadastro inexistente")]
    [MemberData(nameof(Operacoes))]
    public async Task SemConcessao_404(string operacao)
    {
        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(Guid.NewGuid(), operacao);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Theory(DisplayName = "A concessão em outra unidade não abre a unidade da rota")]
    [MemberData(nameof(Operacoes))]
    public async Task ConcessaoEmOutraUnidade_404(string operacao)
    {
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, Guid.NewGuid());

        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(Guid.NewGuid(), operacao);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Theory(DisplayName = "Outra permissão na unidade da rota não abre o cadastro de assinantes")]
    [MemberData(nameof(Operacoes))]
    public async Task OutraPermissaoNaUnidade_404(string operacao)
    {
        Guid unidade = Guid.NewGuid();
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, unidade, OutraPermissao);

        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(unidade, operacao);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Theory(DisplayName = "A recusa por falta de permissão é igual à de cadastro inexistente para quem tem a permissão")]
    [MemberData(nameof(OperacoesSobreCadastroExistente))]
    public async Task RecusaPorPermissao_IgualAInexistente(string operacao)
    {
        Guid unidade = Guid.NewGuid();
        Guid id = Guid.NewGuid();
        using HttpResponseMessage semPermissao = await EnviarComoLeandroAsync(unidade, operacao, id);
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, unidade);

        using HttpResponseMessage inexistente = await EnviarComoLeandroAsync(unidade, operacao, id);

        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Identidade(await ProblemaAsync(inexistente)).Should().Be(Identidade(await ProblemaAsync(semPermissao)));
    }

    [Fact(DisplayName = "A recusa de acesso vem antes do corpo: corpo inválido sem permissão responde 404, e não 422")]
    public async Task SemConcessao_CorpoInvalido_404()
    {
        PedidoDeAssinantes pedido = new(HttpMethod.Post, Colecao(Guid.NewGuid()), new { nome = string.Empty, cpf = "x", email = "x", telefone = "x" });

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, Conta, pedido);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Fact(DisplayName = "A recusa de acesso vem antes da precondição: sem permissão e sem If-Match responde 404, e não 428")]
    public async Task SemConcessao_SemIfMatch_404()
    {
        PedidoDeAssinantes pedido = new(HttpMethod.Post, $"{Colecao(Guid.NewGuid())}/{Guid.NewGuid()}/desativacao");

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, Conta, pedido);

        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Theory(DisplayName = "Sem login, a rota de cada unidade responde 401, e não 404")]
    [MemberData(nameof(Operacoes))]
    public async Task SemLogin_401(string operacao)
    {
        PedidoDeAssinantes pedido = PedidoDa(operacao, Guid.NewGuid(), Guid.NewGuid());
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = new(pedido.Metodo, new Uri(pedido.Url, UriKind.Relative));

        using HttpResponseMessage resposta = await client.SendAsync(request);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact(DisplayName = "A leitura de contatos permitida nunca é guardada em cache, ainda que o cadastro não exista")]
    public async Task Contatos_ComPermissao_NaoGuardaEmCache()
    {
        Guid unidade = Guid.NewGuid();
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, unidade);

        using HttpResponseMessage resposta = await EnviarComoLeandroAsync(unidade, "contatos");

        resposta.Headers.CacheControl.Should().NotBeNull();
        resposta.Headers.CacheControl.NoStore.Should().BeTrue();
        await RespostaDeNaoEncontrado.ConferirAsync(resposta, CodigoNaoEncontrado);
    }

    [Fact(DisplayName = "A recusa de cadastro com dados inválidos não repete nome, CPF, e-mail nem telefone informados")]
    public async Task Cadastrar_Recusa_NaoRepeteDadoPessoal()
    {
        Guid unidade = Guid.NewGuid();
        await ConcederNaUnidadeAsync(_fixture.Factory.Services, Conta, unidade);
        PedidoDeAssinantes pedido = new(HttpMethod.Post, Colecao(unidade), new { nome = string.Empty, cpf = "54708076220", email = "pessoa.teste@example.org", telefone = "+5594999990000" });

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, Conta, pedido);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string texto = await resposta.Content.ReadAsStringAsync();
        texto.Should().NotContain("54708076220").And.NotContain("pessoa.teste@example.org").And.NotContain("+5594999990000");
    }

    private async Task<HttpResponseMessage> EnviarComoLeandroAsync(Guid unidade, string operacao, Guid? id = null)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        return await EnviarAsync(client, Conta, PedidoDa(operacao, unidade, id ?? Guid.NewGuid()));
    }

    private static PedidoDeAssinantes PedidoDa(string operacao, Guid unidade, Guid id)
    {
        string colecao = Colecao(unidade);
        string item = $"{colecao}/{id}";
        return operacao switch
        {
            "listar" => new(HttpMethod.Get, colecao),
            "obter" => new(HttpMethod.Get, item),
            "contatos" => new(HttpMethod.Get, $"{item}/contatos"),
            "cadastrar" => new(HttpMethod.Post, colecao, new { nome = "Pessoa de Teste", cpf = "54708076223", email = "pessoa.teste@example.org", telefone = "+5594999990000" }),
            "alterar" => new(HttpMethod.Patch, item, new { nome = "Outro Nome" }, RevisaoValida),
            "transferir" => new(HttpMethod.Post, $"{item}/transferencia", new { unidadeDeDestinoId = Guid.NewGuid() }, RevisaoValida),
            "desativar" => new(HttpMethod.Post, $"{item}/desativacao", null, RevisaoValida),
            _ => PedidoDeReativacaoReenvioOuRemocao(operacao, item),
        };
    }

    private static PedidoDeAssinantes PedidoDeReativacaoReenvioOuRemocao(string operacao, string item) =>
        operacao switch
        {
            "reativar" => new(HttpMethod.Post, $"{item}/reativacao", null, RevisaoValida),
            "reenviar" => new(HttpMethod.Post, $"{item}/reenvio-do-convite", null, RevisaoValida),
            "remover" => new(HttpMethod.Delete, item, null, RevisaoValida),
            _ => throw new ArgumentOutOfRangeException(nameof(operacao), operacao, "Operação desconhecida."),
        };
}
