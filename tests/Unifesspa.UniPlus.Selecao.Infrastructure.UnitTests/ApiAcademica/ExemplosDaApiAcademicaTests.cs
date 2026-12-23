namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Text.Json;

using AwesomeAssertions;

using Json.Schema;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A consulta diante das respostas de exemplo e do contrato entregues pela equipe da API acadêmica.</summary>
public sealed class ExemplosDaApiAcademicaTests
{
    private const string Caminho = "/api/academico/discentes/vinculo-ativo-de-graduacao/consulta";
    private const string Midia = "application/vnd.unifesspa.academico.discentes.v1+json";

    private static readonly Cpf[] TresPessoas =
        [PersonasDeTeste.KevinCarvalho, PersonasDeTeste.FernandaDrumond, PersonasDeTeste.ErickIsaacRamos];

    [Fact]
    public async Task Exemplo200_TresPosicoes_AssociaCadaRespostaAoCpfDaPosicao()
    {
        using CenarioDaApiAcademica cenario = new(_ => ExemploDaApiAcademica.Ler("200-tres-posicoes").Responder());

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(TresPessoas);

        resultado.Should().BeOfType<VinculosObtidos>().Which.PossuiVinculoAtivo.Should().BeEquivalentTo(new Dictionary<Cpf, bool>
        {
            [PersonasDeTeste.KevinCarvalho] = true,
            [PersonasDeTeste.FernandaDrumond] = false,
            [PersonasDeTeste.ErickIsaacRamos] = false,
        });
    }

    [Theory]
    [InlineData("422-cpf-invalido")]
    [InlineData("422-lista-vazia")]
    [InlineData("422-mais-de-500")]
    public async Task Exemplo422_PedidoRecusado_RespostaInesperadaSemRepetir(string exemplo)
    {
        using CenarioDaApiAcademica cenario = new(_ => ExemploDaApiAcademica.Ler(exemplo).Responder());

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(TresPessoas);

        resultado.Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.RespostaInesperada));
        cenario.Consultas.Should().ContainSingle();
    }

    [Theory]
    [InlineData("500-erro-interno")]
    [InlineData("503-sigaa-fora-do-ar")]
    public async Task Exemplo5xx_FalhaDaApi_IndisponivelDepoisDeUmaSoRepeticao(string exemplo)
    {
        using CenarioDaApiAcademica cenario = new(_ => ExemploDaApiAcademica.Ler(exemplo).Responder());

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarAsync(TresPessoas);
        await cenario.Relogio.ConcluirEsperaAsync(TimeSpan.FromMilliseconds(200));

        (await consulta).Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.Indisponivel));
        cenario.Consultas.Should().HaveCount(2);
    }

    // O 401 é reenviado uma vez com outro token; o 403 não.
    [Theory]
    [InlineData("401-sem-token", 2)]
    [InlineData("403-conta-sem-permissao", 1)]
    public async Task Exemplo401E403_CredencialRecusada_AcessoRecusado(string exemplo, int envios)
    {
        using CenarioDaApiAcademica cenario = new(_ => ExemploDaApiAcademica.Ler(exemplo).Responder());

        ResultadoDaConsultaDoVinculo resultado = await cenario.ConsultarAsync(TresPessoas);

        resultado.Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.AcessoRecusado));
        cenario.Consultas.Should().HaveCount(envios);
    }

    [Fact]
    public async Task Pedido_ObedeceAoContratoDaOperacao()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo(3));
        using JsonDocument contrato = ExemploDaApiAcademica.LerArquivo("trecho-openapi");

        await cenario.ConsultarAsync(TresPessoas);

        HttpRequestMessage pedido = cenario.Requisicoes[^1];
        JsonElement operacao = contrato.RootElement.GetProperty("paths").GetProperty(pedido.RequestUri!.AbsolutePath).GetProperty("post");
        pedido.Method.Should().Be(HttpMethod.Post);
        pedido.RequestUri.Should().Be(new Uri($"https://{CenarioDaApiAcademica.Servidor}{Caminho}"));
        Midias(operacao.GetProperty("requestBody")).Should().Contain(pedido.Content!.Headers.ContentType!.MediaType);
        Midias(operacao.GetProperty("responses").GetProperty("200")).Should().Equal(Midia).And.Equal(pedido.Headers.Accept.Select(aceita => aceita.ToString()));
    }

    [Fact]
    public async Task Pedido_CorpoObedeceAoEsquemaEMantemAOrdem()
    {
        using CenarioDaApiAcademica cenario = new(_ => CenarioDaApiAcademica.NinguemComVinculo(3));
        using JsonDocument contrato = ExemploDaApiAcademica.LerArquivo("trecho-openapi");
        JsonSchema esquema = JsonSchema.FromText(contrato.RootElement.GetProperty("components").GetProperty("schemas")
            .GetProperty("ConsultarVinculoAtivoPorCpfsRequest").GetRawText());

        await cenario.ConsultarAsync(TresPessoas);

        using JsonDocument corpo = JsonDocument.Parse(cenario.Consultas.Single().Corpo);
        esquema.Evaluate(corpo.RootElement).IsValid.Should().BeTrue();
        corpo.RootElement.GetProperty("cpfs").EnumerateArray().Select(cpf => cpf.GetString())
            .Should().Equal(TresPessoas.Select(cpf => cpf.Valor));
    }

    private static IEnumerable<string> Midias(JsonElement corpo) =>
        corpo.GetProperty("content").EnumerateObject().Select(midia => midia.Name);
}
