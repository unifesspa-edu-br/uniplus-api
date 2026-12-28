namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Portarias;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

using Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// A resposta 200 da consulta de conta publica o nome, o CPF e as duas situações da pessoa na portaria, os quatro
/// obrigatórios: quem consome o contrato os recebe sempre presentes e nunca nulos.
/// </summary>
public sealed class ContaParaPortariaNoContratoTests
{
    private const string Caminho = "/consulta-de-conta";

    private static readonly Lazy<Task<JsonNode>> Documento = new(GerarDocumentoAsync);

    [Fact(DisplayName = "A resposta 200 publica nome, cpf, jaConstaNaPortaria e termoAproveitado como obrigatórios")]
    public async Task Resposta200_PublicaOsQuatroCamposComoObrigatorios()
    {
        JsonNode esquema = await EsquemaDaResposta200Async();

        esquema["required"]!.AsArray().Select(campo => campo!.GetValue<string>())
            .Should().BeEquivalentTo("nome", "cpf", "jaConstaNaPortaria", "termoAproveitado");
    }

    [Fact(DisplayName = "A resposta 200 publica só os quatro campos, nenhum deles aceitando nulo")]
    public async Task Resposta200_PublicaSoOsQuatroCamposSemNulo()
    {
        JsonNode esquema = await EsquemaDaResposta200Async();

        JsonObject propriedades = esquema["properties"]!.AsObject();
        propriedades.Select(campo => campo.Key).Should().BeEquivalentTo("nome", "cpf", "jaConstaNaPortaria", "termoAproveitado");
        propriedades.SelectMany(campo => TiposDoCampo(campo.Value!)).Should().NotContain("null");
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
        app.MapPost(Caminho, () => Results.Ok()).Produces<ContaParaPortariaDto>(StatusCodes.Status200OK);
        await app.StartAsync();

        OpenApiDocument gerado = await app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>(documento).GetOpenApiDocumentAsync();
        using StringWriter texto = new();
        gerado.SerializeAsV31(new OpenApiJsonWriter(texto));

        return JsonNode.Parse(texto.ToString())!;
    }
}
