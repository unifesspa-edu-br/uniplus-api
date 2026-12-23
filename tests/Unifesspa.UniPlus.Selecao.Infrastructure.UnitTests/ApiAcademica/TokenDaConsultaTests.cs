namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.Geo;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TokensDeServico;

/// <summary>O token com que a consulta sai, a renovação dele e as falhas ao obtê-lo.</summary>
public sealed class TokenDaConsultaTests
{
    [Fact]
    public async Task Consultar_TokenRecusado_RenovaEReenviaOMesmoCorpo()
    {
        using CenarioDaApiAcademica cenario = new(recebida => recebida.Token == "token-1"
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : CenarioDaApiAcademica.NinguemComVinculo());

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarUmaPessoaAsync();

        resultado.Should().BeOfType<VinculosObtidos>();
        cenario.Consultas.Select(consulta => consulta.Token).Should().Equal("token-1", "token-2");
        cenario.Consultas[1].Corpo.Should().Be(cenario.Consultas[0].Corpo);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "{}")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}")]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, "<html>")]
    public async Task Consultar_KeycloakNaoEntregaOToken_AcessoRecusadoSemEnviarOsCpfs(HttpStatusCode status, string corpo)
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        cenario.DoKeycloak = _ => Task.FromResult(RespostasSimuladas.Json(corpo, status));

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarUmaPessoaAsync();

        resultado.Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.AcessoRecusado));
        cenario.Consultas.Should().BeEmpty();
        cenario.Rede.Recebidas.Should().ContainSingle();
    }

    [Fact]
    public async Task Consultar_KeycloakForaDoAr_IndisponivelDepoisDeUmaRepeticao()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo());
        cenario.DoKeycloak = _ => Task.FromException<HttpResponseMessage>(new HttpRequestException("sem rota"));

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.Relogio.ConcluirEsperaAsync(TimeSpan.FromMilliseconds(200));

        (await consulta).Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Indisponivel));
        cenario.Rede.Recebidas.Should().HaveCount(2);
    }

    [Fact]
    public async Task Consultar_AoLadoDoGeo_NaoTrocaTokenNemEscopo()
    {
        using CenarioDaApiAcademica cenario = new(
            (_, _) => Task.FromResult(CenarioDaApiAcademica.NinguemComVinculo()), OpcoesComOGeo(), servicos => servicos.AddGeoClient());

        await cenario.ConsultarUmaPessoaAsync();
        string tokenDoGeo = await cenario.Servico<GeoTokenProvider>().ObterAsync(CancellationToken.None);
        await cenario.ConsultarUmaPessoaAsync();

        tokenDoGeo.Should().Be("token-2");
        cenario.Consultas.Select(consulta => consulta.Token).Should().Equal("token-1", "token-1");
        cenario.Rede.RecebidasEm(RespostasSimuladas.ServidorDoKeycloak).Select(pedido => pedido.Corpo).Should().Equal(
            $"grant_type=client_credentials&client_id=cliente-da-api-academica&client_secret={CenarioDaApiAcademica.Segredo}&scope=academico%3Aleitura",
            "grant_type=client_credentials&client_id=cliente-do-geo&client_secret=segredo-do-geo");
    }

    private static Dictionary<string, string?> OpcoesComOGeo() => new(CenarioDaApiAcademica.OpcoesValidas())
    {
        ["Geo:BaseUrl"] = "https://geo.exemplo.test",
        ["Geo:OAuth:TokenEndpoint"] = RespostasSimuladas.EnderecoDoToken,
        ["Geo:OAuth:ClientId"] = "cliente-do-geo",
        ["Geo:OAuth:ClientSecret"] = "segredo-do-geo",
    };
}
