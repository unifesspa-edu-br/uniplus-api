namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Infrastructure.TokensDeServico;

/// <summary>O envio autenticado de uma requisição com corpo e a separação entre serviços.</summary>
public sealed class AutenticacaoDeServicoHandlerTests
{
    private const string ServidorConsultado = "servico.exemplo.test";
    private const string Corpo = """{"consulta":"exemplo"}""";

    private static readonly Uri Endereco = new($"https://{ServidorConsultado}/consultas");

    [Fact]
    public async Task Post_TokenAceito_EnviaOCorpoUmaVez()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa("{}"));
        using ProvedorDeTokenDeTeste tokens = new(rede, ProvedorDeTokenDeTeste.Credencial("cliente-a"));

        HttpStatusCode status = await EnviarPostAsync(rede, tokens);

        status.Should().Be(HttpStatusCode.OK);
        rede.RecebidasEm(ServidorConsultado).Should().Equal(new RequisicaoRecebida(Endereco, "token-1", Corpo));
    }

    [Fact]
    public async Task Post_PrimeiroTokenRecusado_ReenviaOMesmoCorpoUmaVez()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa("{}", "token-1"));
        using ProvedorDeTokenDeTeste tokens = new(rede, ProvedorDeTokenDeTeste.Credencial("cliente-a"));

        HttpStatusCode status = await EnviarPostAsync(rede, tokens);

        status.Should().Be(HttpStatusCode.OK);
        rede.RecebidasEm(ServidorConsultado).Should().Equal(
            new RequisicaoRecebida(Endereco, "token-1", Corpo),
            new RequisicaoRecebida(Endereco, "token-2", Corpo));
    }

    [Fact]
    public async Task Post_SegundoTokenTambemRecusado_DevolveARecusa()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa("{}", "token-1", "token-2"));
        using ProvedorDeTokenDeTeste tokens = new(rede, ProvedorDeTokenDeTeste.Credencial("cliente-a"));

        HttpStatusCode status = await EnviarPostAsync(rede, tokens);

        status.Should().Be(HttpStatusCode.Unauthorized);
        rede.RecebidasEm(ServidorConsultado).Should().HaveCount(2);
        rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Should().HaveCount(2);
    }

    [Fact]
    public async Task Post_DuasCredenciais_NaoTrocamTokenNemEscopo()
    {
        using RedeSimulada rede = new(TokenConformeOCliente);
        using ProvedorDeTokenDeTeste tokensDeA = new(rede, ProvedorDeTokenDeTeste.Credencial("cliente-a", "escopo-a"));
        using ProvedorDeTokenDeTeste tokensDeB = new(rede, ProvedorDeTokenDeTeste.Credencial("cliente-b", "escopo-b"));

        await EnviarPostAsync(rede, tokensDeA);
        await EnviarPostAsync(rede, tokensDeB);
        await EnviarPostAsync(rede, tokensDeA);

        rede.RecebidasEm(ServidorConsultado).Select(recebida => recebida.Token).Should().Equal("token-de-a", "token-de-b", "token-de-a");
        rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Select(recebida => recebida.Corpo).Should().Equal(
            "grant_type=client_credentials&client_id=cliente-a&client_secret=segredo-de-cliente-a&scope=escopo-a",
            "grant_type=client_credentials&client_id=cliente-b&client_secret=segredo-de-cliente-b&scope=escopo-b");
    }

    private static HttpResponseMessage TokenConformeOCliente(RequisicaoRecebida recebida) =>
        recebida.Endereco.Host == ServidorConsultado
            ? RespostasSimuladas.Json("{}")
            : RespostasSimuladas.Token(
                recebida.Corpo.Contains("client_id=cliente-a", StringComparison.Ordinal) ? "token-de-a" : "token-de-b");

    private static async Task<HttpStatusCode> EnviarPostAsync(RedeSimulada rede, ProvedorDeTokenDeServico tokens)
    {
        using AutenticacaoDeServicoHandler autenticacao = new(tokens) { InnerHandler = rede };
        using HttpClient cliente = new(autenticacao, disposeHandler: false);
        using CorpoDeLeituraUnica corpo = new(Corpo);

        using HttpResponseMessage resposta = await cliente.PostAsync(Endereco, corpo);
        return resposta.StatusCode;
    }
}
