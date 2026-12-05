namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.DocumentosDoModeloParaTeste;
using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModeloFormularioHttp;
using static Unifesspa.UniPlus.Configuracao.IntegrationTests.ModelosFormulario.ModelosParaTeste;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ModalidadeNaGravacaoDoModeloEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    [Fact]
    public async Task Criar_CondicaoPorModalidadeNasQuatroPosicoes_Retorna201()
    {
        (Guid termo, Guid versao) = await GravarTermoAsync();
        JsonObject modelo = JsonSerializer.SerializeToNode(Habilitacao(CodigoUnico()))!.AsObject();
        JsonNode conteudo = modelo["conteudo"]!;
        conteudo["itens"]![1]!["regras"]!["exibicao"] = Condicao();
        conteudo["paginas"]![0]!["exibicao"] = Condicao();
        conteudo["termos"] = Termos(termo, versao);
        conteudo["conjuntoDeDocumentos"] = ConjuntoCom(new JsonArray(Documento(quando: Condicao())));
        using HttpClient client = fixture.Factory.CreateClient();
        HttpResponseMessage resposta = await EnviarAsync(client, HttpMethod.Post, Base, modelo);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private async Task<(Guid, Guid)> GravarTermoAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TermoConsentimento termo = TermoConsentimento.Criar($"Termo {Guid.NewGuid()}", "Texto", "Base legal").Value!;
        DateTimeOffset instante = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        termo.MarcarRevisado("admin", instante);
        TermoConsentimentoVersao versao = termo.Promover("admin", instante).Value!;
        banco.Add(termo);
        await banco.SaveChangesAsync();
        return (termo.Id, versao.Id);
    }

    private static JsonArray Condicao() => JsonNode.Parse("""[[{"dado":"MODALIDADE","operador":"ALGUM_DE","valor":["AC_PCD"]}]]""")!.AsArray();

    private static JsonArray Termos(Guid termo, Guid versao) => new(new JsonObject
    {
        ["codigo"] = "CONSULTA",
        ["ordem"] = 0,
        ["termo"] = new JsonObject { ["termoId"] = termo, ["versaoId"] = versao },
        ["regras"] = new JsonObject { ["exibicao"] = Condicao(), ["obrigatoriedade"] = new JsonObject { ["tipo"] = "SEMPRE" } },
    });
}
