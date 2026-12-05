namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;
using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModelosParaTeste;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DadoConhecidoDepoisDaInscricaoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Theory]
    [InlineData(true, HttpStatusCode.UnprocessableEntity)]
    [InlineData(false, HttpStatusCode.Created)]
    public async Task Criar_ModeloCitaModalidadeDaConvocacao_ConfereFase(bool inscricao, HttpStatusCode status)
    {
        JsonObject modelo = JsonSerializer.SerializeToNode(inscricao ? Inscricao(CodigoUnico()) : Habilitacao(CodigoUnico()))!.AsObject();
        JsonNode item = modelo["conteudo"]!["itens"]![inscricao ? 0 : 1]!;
        item["regras"]!["exibicao"] = JsonNode.Parse("""[[{"dado":"MODALIDADE_CONVOCACAO","operador":"ALGUM_DE","valor":["AC"]}]]""");
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(status, corpo);
        if (inscricao)
        {
            corpo.Should().Contain("uniplus.configuracao.modelo_formulario.dado_conhecido_depois_da_inscricao");
        }
    }
}
