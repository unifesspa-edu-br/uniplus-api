namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

/// <summary>Cada falha ao obter o token vira a exceção do cliente do Geo, com o texto que identifica a causa.</summary>
public sealed class FalhasDeAutenticacaoTests
{
    private const string EnderecoInvalido = "Geo:OAuth:TokenEndpoint não está configurado com uma URL HTTP/HTTPS absoluta válida.";
    private const string CredencialAusente = "Geo:OAuth:ClientId e Geo:OAuth:ClientSecret são obrigatórios para autenticar no Geo.";
    private const string TokenInvalido = "O Keycloak respondeu à autenticação do cliente do Geo sem um access_token válido.";

    [Theory]
    [InlineData("", "cliente", "segredo", EnderecoInvalido)]
    [InlineData("/realms/unifesspa/token", "cliente", "segredo", EnderecoInvalido)]
    [InlineData("ftp://keycloak.exemplo.test/token", "cliente", "segredo", EnderecoInvalido)]
    [InlineData(RespostasSimuladas.EnderecoDoToken, " ", "segredo", CredencialAusente)]
    [InlineData(RespostasSimuladas.EnderecoDoToken, "cliente", " ", CredencialAusente)]
    public async Task Obter_ConfiguracaoIncompleta_FalhaSemChamarARede(
        string endereco, string cliente, string segredo, string mensagem)
    {
        GeoOAuthOptions credencial = new() { TokenEndpoint = endereco, ClientId = cliente, ClientSecret = segredo };
        using RedeSimulada rede = new(RespostasSimuladas.TokensNumerados());

        GeoAutenticacaoException falha = await FalhaAoObterAsync(rede, credencial);

        falha.Message.Should().Be(mensagem);
        rede.Recebidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"access_token":" ","expires_in":300}""")]
    [InlineData("""{"access_token":"token-1"}""")]
    [InlineData("""{"access_token":"token-1","expires_in":0}""")]
    [InlineData("""{"access_token":"token-1","expires_in":-1}""")]
    public async Task Obter_RespostaSemTokenOuSemValidade_Falha(string corpo)
    {
        using RedeSimulada rede = new(_ => RespostasSimuladas.Json(corpo));

        GeoAutenticacaoException falha = await FalhaAoObterAsync(rede);

        falha.Message.Should().Be(TokenInvalido);
    }

    [Fact]
    public async Task Obter_CorpoQueNaoEJson_FalhaELevaACausa()
    {
        using RedeSimulada rede = new(_ => RespostasSimuladas.Json("<html>"));

        GeoAutenticacaoException falha = await FalhaAoObterAsync(rede);

        falha.Message.Should().Be("O Keycloak respondeu à autenticação do cliente do Geo com um corpo fora do contrato.");
        falha.InnerException.Should().BeOfType<JsonException>();
    }

    [Fact]
    public async Task Obter_CredencialRecusada_FalhaERegistraOStatusSemOSegredo()
    {
        RegistroDeLog<GeoTokenProvider> registro = new();
        using RedeSimulada rede = new(_ => RespostasSimuladas.Json("{}", HttpStatusCode.Unauthorized));

        GeoAutenticacaoException falha = await FalhaAoObterAsync(rede, registro: registro);

        falha.Message.Should().Be("O Keycloak recusou a autenticação client_credentials do cliente do Geo com status 401.");
        registro.Mensagens.Should().Equal((
            LogLevel.Error,
            "O Keycloak recusou a autenticação client_credentials do cliente do Geo. ClientId=cliente-do-geo Status=401"));
    }

    [Fact]
    public async Task Obter_DepoisDeUmaFalha_TentaDeNovo()
    {
        Queue<HttpResponseMessage> respostas = new(
            [RespostasSimuladas.Json("{}", HttpStatusCode.ServiceUnavailable), RespostasSimuladas.Token("token-1")]);
        using RedeSimulada rede = new(_ => respostas.Dequeue());
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede);
        Func<Task> primeiroPedido = () => provedor.ObterAsync(CancellationToken.None);
        await primeiroPedido.Should().ThrowAsync<GeoAutenticacaoException>();

        string token = await provedor.ObterAsync(CancellationToken.None);

        token.Should().Be("token-1");
    }

    private static async Task<GeoAutenticacaoException> FalhaAoObterAsync(
        RedeSimulada rede, GeoOAuthOptions? credencial = null, ILogger<GeoTokenProvider>? registro = null)
    {
        using GeoTokenProvider provedor = ProvedorDoGeoDeTeste.Criar(rede, credencial, registro: registro);
        Func<Task> obter = () => provedor.ObterAsync(CancellationToken.None);

        return (await obter.Should().ThrowExactlyAsync<GeoAutenticacaoException>()).Which;
    }
}
