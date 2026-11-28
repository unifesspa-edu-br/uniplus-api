namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;

/// <summary>
/// A leitura devolve o operador com código e rótulo, mas a gravação continua recebendo só o código: o
/// objeto no lugar do código é recusado como pedido malformado, sem repetir o que veio no pedido.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class OperadorComoObjetoNaGravacaoDoModeloEndpointTests
{
    private const string RotuloEnviado = "texto-ficticio-do-operador";

    private readonly ConfiguracaoEndpointFixture _fixture;

    public OperadorComoObjetoNaGravacaoDoModeloEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "O operador enviado como objeto com código e rótulo é recusado como pedido malformado, sem repetir o rótulo")]
    public async Task Criar_OperadorComoObjeto_RecusaComoMalformadoSemRepetirOValor()
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        JsonNode modelo = JsonSerializer.SerializeToNode(ModelosParaTeste.Habilitacao(CodigoUnico()))!;
        JsonObject condicao = modelo["conteudo"]!["itens"]![1]!["regras"]!["exibicao"]![0]![0]!.AsObject();
        condicao["operador"] = new JsonObject { ["codigo"] = "IGUAL", ["rotulo"] = RotuloEnviado };

        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.BadRequest, corpo);
        corpo.Should().Contain("uniplus.requisicao.malformada").And.NotContain(RotuloEnviado);
    }
}
