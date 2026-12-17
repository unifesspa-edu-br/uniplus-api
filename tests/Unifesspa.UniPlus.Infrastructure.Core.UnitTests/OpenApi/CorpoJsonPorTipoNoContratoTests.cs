namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.OpenApi;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.OpenApi.Apoio;

public sealed class CorpoJsonPorTipoNoContratoTests
{
    private const string Caminho = "/consultas";

    private static readonly Lazy<Task<DocumentoPublicado>> Documento = new(() =>
        GeradorDeDocumentoDeTeste.GerarAsync(static app =>
            app.MapPost(Caminho, () => Results.Ok()).WithMetadata(new CorpoJsonAttribute(typeof(CorpoDeConsultaDeExemplo)))));

    [Fact(DisplayName = "O corpo descrito por tipo é obrigatório e application/json")]
    public async Task CorpoPorTipo_EObrigatorioEJson()
    {
        DocumentoPublicado documento = await Documento.Value;

        JsonNode corpo = documento.CorpoDaOperacao(Caminho, "post");

        corpo["required"]!.GetValue<bool>().Should().BeTrue();
        corpo["content"]!.AsObject().Select(media => media.Key).Should().Equal("application/json");
    }

    [Fact(DisplayName = "O corpo descrito por tipo traz o esquema do tipo, com o campo obrigatório")]
    public async Task CorpoPorTipo_TrazOEsquemaDoTipoComOCampoObrigatorio()
    {
        DocumentoPublicado documento = await Documento.Value;

        JsonNode esquema = documento.Resolver(documento.CorpoDaOperacao(Caminho, "post")["content"]!["application/json"]!["schema"]!);

        esquema["type"]!.GetValue<string>().Should().Be("object");
        esquema["properties"]!.AsObject().Select(propriedade => propriedade.Key).Should().Equal("cpf");
        esquema["required"]!.AsArray().Select(campo => campo!.GetValue<string>()).Should().Equal("cpf");
    }

    [Fact(DisplayName = "O corpo descrito por tipo não aceita tipo nulo")]
    public void CorpoPorTipo_TipoNulo_Lanca()
    {
        Func<CorpoJsonAttribute> semTipo = () => new CorpoJsonAttribute((Type)null!);

        semTipo.Should().Throw<ArgumentNullException>();
    }

    private sealed class CorpoDeConsultaDeExemplo
    {
        public required string Cpf { get; init; }
    }
}
