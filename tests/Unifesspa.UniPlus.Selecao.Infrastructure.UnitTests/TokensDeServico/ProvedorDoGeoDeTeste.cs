namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

/// <summary>Cria o provedor de token do Geo sobre a rede simulada, com uma credencial válida.</summary>
internal static class ProvedorDoGeoDeTeste
{
    public const string Segredo = "segredo-do-geo";
    public const int MargemEmSegundos = 30;

    public static GeoOAuthOptions CredencialValida(string? escopo = null) => new()
    {
        TokenEndpoint = RespostasSimuladas.EnderecoDoToken,
        ClientId = "cliente-do-geo",
        ClientSecret = Segredo,
        Scope = escopo,
        MargemDeRenovacaoEmSegundos = MargemEmSegundos,
    };

    public static GeoTokenProvider Criar(
        RedeSimulada rede,
        GeoOAuthOptions? credencial = null,
        TimeProvider? relogio = null,
        ILogger<GeoTokenProvider>? registro = null)
    {
        GeoOptions opcoes = new() { BaseUrl = "https://geo.exemplo.test", OAuth = credencial ?? CredencialValida() };

        return new GeoTokenProvider(
            ClientesSobre(rede, GeoTokenProvider.NomeDoClienteHttp),
            Options.Create(opcoes),
            registro ?? NullLogger<GeoTokenProvider>.Instance,
            relogio ?? TimeProvider.System);
    }

    /// <summary>Só o cliente HTTP com este nome chega à rede simulada.</summary>
    public static IHttpClientFactory ClientesSobre(RedeSimulada rede, string nomeDoClienteHttp)
    {
        IHttpClientFactory clientes = Substitute.For<IHttpClientFactory>();
        clientes.CreateClient(nomeDoClienteHttp).Returns(_ => new HttpClient(rede, disposeHandler: false));
        return clientes;
    }
}
