namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>
/// A resposta 200 da consulta de conta publica exatamente o identificador da conta, o nome para exibição e o CPF, os três
/// obrigatórios: quem consome o contrato os recebe sempre presentes e nunca nulos.
/// </summary>
public sealed class ContaParaDesignacaoNoContratoTests
{
    private const string Caminho = "/consulta-de-conta";

    private static readonly Lazy<Task<JsonNode>> Documento = new(GerarDocumentoAsync);

    [Fact(DisplayName = "A resposta 200 publica contaId, nomeParaExibicao e cpf como obrigatórios")]
    public async Task Resposta200_PublicaOsTresCamposComoObrigatorios()
    {
        JsonNode esquema = await EsquemaDaResposta200Async();

        esquema["required"]!.AsArray().Select(campo => campo!.GetValue<string>())
            .Should().BeEquivalentTo("contaId", "nomeParaExibicao", "cpf");
    }

    [Fact(DisplayName = "A resposta 200 publica só os três campos, cada um como texto que não aceita nulo")]
    public async Task Resposta200_PublicaSoOsTresCamposComoTextoSemNulo()
    {
        JsonNode esquema = await EsquemaDaResposta200Async();

        JsonObject propriedades = esquema["properties"]!.AsObject();
        propriedades.Select(campo => campo.Key).Should().BeEquivalentTo("contaId", "nomeParaExibicao", "cpf");
        propriedades.Select(campo => TiposDoCampo(campo.Value!)).Should().OnlyContain(tipos => tipos.SequenceEqual(new[] { "string" }));
    }

    private static string[] TiposDoCampo(JsonNode campo) =>
        campo["type"] is JsonArray lista
            ? [.. lista.Select(tipo => tipo!.GetValue<string>())]
            : [campo["type"]!.GetValue<string>()];

    private static async Task<JsonNode> EsquemaDaResposta200Async()
    {
        JsonNode raiz = await Documento.Value;
        JsonNode resposta = raiz["paths"]![Caminho]!["post"]!["responses"]!["200"]!;
        string referencia = resposta["content"]!.AsObject().First().Value!["schema"]!["$ref"]!.GetValue<string>();

        return raiz["components"]!["schemas"]![referencia[(referencia.LastIndexOf('/') + 1)..]]!;
    }

    private static async Task<JsonNode> GerarDocumentoAsync()
    {
        string documento = $"consulta-de-conta-{Guid.NewGuid():N}";
        WebApplicationBuilder construtor = WebApplication.CreateBuilder();
        construtor.WebHost.UseUrls("http://127.0.0.1:0");
        construtor.Services.AddUniPlusJsonOptions();
        construtor.Services.AddUniPlusOpenApi(documento, construtor.Configuration);
        await using WebApplication app = construtor.Build();
        app.MapPost(Caminho, () => Results.Ok()).Produces<ContaParaDesignacaoDto>(StatusCodes.Status200OK);
        await app.StartAsync();

        OpenApiDocument gerado = await app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>(documento).GetOpenApiDocumentAsync();
        using StringWriter texto = new();
        gerado.SerializeAsV31(new OpenApiJsonWriter(texto));

        return JsonNode.Parse(texto.ToString())!;
    }
}
