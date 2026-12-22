namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

using Refit;

using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;

/// <summary>O cliente do Geo montado pelo registro real, com a rede simulada, quando o Geo recusa o token.</summary>
public sealed class RecusaDoTokenPeloGeoTests
{
    private const string ServidorDoGeo = "geo.exemplo.test";
    private const string Cep = """{"cidade":"Marabá","codigoIbge":"1504208","uf":"PA"}""";

    [Fact]
    public async Task Consultar_PrimeiroTokenRecusado_RenovaEReenviaUmaVez()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa(Cep, "token-1"));
        await using ServiceProvider servicos = MontarClienteDoGeo(rede);

        HttpStatusCode? status = await ConsultarCepAsync(servicos);

        status.Should().Be(HttpStatusCode.OK);
        rede.RecebidasEm(ServidorDoGeo).Select(recebida => recebida.Token).Should().Equal("token-1", "token-2");
        rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Should().HaveCount(2);
    }

    [Fact]
    public async Task Consultar_DepoisDaRenovacao_UsaOTokenRenovado()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa(Cep, "token-1"));
        await using ServiceProvider servicos = MontarClienteDoGeo(rede);

        await ConsultarCepAsync(servicos);
        await ConsultarCepAsync(servicos);

        rede.RecebidasEm(ServidorDoGeo).Select(recebida => recebida.Token).Should().Equal("token-1", "token-2", "token-2");
        rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Should().HaveCount(2);
    }

    [Fact]
    public async Task Consultar_SegundoTokenTambemRecusado_DevolveARecusa()
    {
        using RedeSimulada rede = new(RespostasSimuladas.ServicoQueRecusa(Cep, "token-1", "token-2"));
        await using ServiceProvider servicos = MontarClienteDoGeo(rede);

        HttpStatusCode? status = await ConsultarCepAsync(servicos);

        status.Should().Be(HttpStatusCode.Unauthorized);
        rede.RecebidasEm(ServidorDoGeo).Select(recebida => recebida.Token).Should().Equal("token-1", "token-2");
        rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Should().HaveCount(2);
    }

    private static async Task<HttpStatusCode?> ConsultarCepAsync(ServiceProvider servicos)
    {
        using ApiResponse<CepResolvidoResponse> resposta =
            await servicos.GetRequiredService<IGeoApi>().ResolverCepAsync("68500000");
        return resposta.StatusCode;
    }

    private static ServiceProvider MontarClienteDoGeo(RedeSimulada rede)
    {
        ServiceCollection servicos = new();
        servicos.AddLogging();
        servicos.AddSingleton(Configuracao());
        servicos.AddSingleton(TimeProvider.System);
        servicos.AddGeoClient();
        servicos.ConfigureAll<HttpClientFactoryOptions>(opcoes =>
            opcoes.HttpMessageHandlerBuilderActions.Add(construtor => construtor.PrimaryHandler = rede));

        return servicos.BuildServiceProvider();
    }

    private static IConfiguration Configuracao() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Geo:BaseUrl"] = $"https://{ServidorDoGeo}",
            ["Geo:OAuth:TokenEndpoint"] = RespostasSimuladas.EnderecoDoToken,
            ["Geo:OAuth:ClientId"] = "cliente-do-geo",
            ["Geo:OAuth:ClientSecret"] = "segredo-do-geo",
        })
        .Build();
}
