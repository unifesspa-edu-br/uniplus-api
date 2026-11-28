namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.OpenApi;

using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using AwesomeAssertions;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.OpenApi.Apoio;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public sealed class CamposObrigatoriosNoContratoTests
{
    private const string Componente = nameof(PedidoComMarcas);

    private static readonly Lazy<Task<DocumentoPublicado>> Documento = new(() =>
        GeradorDeDocumentoDeTeste.GerarAsync(static app => app.MapPost("/pedidos", (PedidoComMarcas pedido) => pedido)));

    private static readonly Lazy<Task<DocumentoPublicado>> DocumentoComOmissao = new(() =>
        GeradorDeDocumentoDeTeste.GerarAsync(static app => app.MapPost("/omissoes", (PedidoComOmissao pedido) => pedido)));

    [Fact(DisplayName = "O objeto marcado como obrigatório sai só como referência, com a descrição, e consta em required")]
    public async Task ObjetoMarcado_SaiSoComoReferenciaEConstaEmRequired()
    {
        DocumentoPublicado documento = await Documento.Value;

        JsonNode objeto = documento.Propriedade(Componente, "objeto");

        DocumentoPublicado.Referencia(objeto).Should().Be("#/components/schemas/DetalheDoPedido");
        objeto["oneOf"].Should().BeNull();
        objeto.Texto("description").Should().Be("Os detalhes do pedido.");
        documento.Componente(Componente).Campo("required").Textos().Should().Contain("objeto");
    }

    [Fact(DisplayName = "O objeto anulável sem a marca continua com a alternativa nula")]
    public async Task ObjetoSemMarca_ContinuaComAlternativaNula()
    {
        DocumentoPublicado documento = await Documento.Value;

        AceitaNulo(documento.Propriedade(Componente, "objetoOpcional")).Should().BeTrue();
        documento.Componente(Componente).Campo("required").Textos().Should().NotContain("objetoOpcional");
    }

    [Theory(DisplayName = "O texto, a lista, o sim ou não, o enum e o instante marcados como obrigatórios não aceitam nulo e constam em required")]
    [InlineData("texto")]
    [InlineData("lista")]
    [InlineData("simOuNao")]
    [InlineData("situacao")]
    [InlineData("instante")]
    public async Task CampoMarcado_NaoAceitaNuloEConstaEmRequired(string campo)
    {
        DocumentoPublicado documento = await Documento.Value;

        AceitaNulo(documento.Propriedade(Componente, campo)).Should().BeFalse();
        documento.Componente(Componente).Campo("required").Textos().Should().Contain(campo);
    }

    [Fact(DisplayName = "O campo obrigatório no contrato entra em required do objeto e sai sem aceitar nulo")]
    public async Task ObrigatorioNoContrato_EntraEmRequiredESaiSemNulo()
    {
        ObrigatorioNoContratoSchemaTransformer transformer = new(new CamposObrigatoriosNoContrato(new NomesDosComponentes()));
        OpenApiSchema objeto = new();
        OpenApiSchema campo = new() { Type = JsonSchemaType.String | JsonSchemaType.Null };

        await transformer.TransformAsync(objeto, ContextoDoTipo(typeof(PedidoComMarcas)), CancellationToken.None);
        await transformer.TransformAsync(campo, ContextoDaPropriedade(typeof(PedidoComMarcas), "texto"), CancellationToken.None);

        objeto.Required.Should().BeEquivalentTo(["objeto", "texto", "lista", "simOuNao", "situacao", "instante"]);
        campo.Type.Should().Be(JsonSchemaType.String);
    }

    [Fact(DisplayName = "A descrição que está só na alternativa passa para o ramo que sobra")]
    public async Task DescricaoSoNaAlternativa_PassaParaORamo()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Description = "Os detalhes.", OneOf = [Nulo(), new OpenApiSchemaReference("Detalhe")] });

        await TransformarAsync(documento);

        IOpenApiSchema campo = documento.Components!.Schemas!["Pedido"].Properties!["campo"];
        campo.Should().BeOfType<OpenApiSchemaReference>().Which.Reference.Id.Should().Be("Detalhe");
        campo.Description.Should().Be("Os detalhes.");
    }

    [Fact(DisplayName = "A alternativa anyOf com nulo também sai só como o ramo")]
    public async Task AlternativaAnyOf_SaiSoComoORamo()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { AnyOf = [Nulo(), new OpenApiSchemaReference("Detalhe")] });

        await TransformarAsync(documento);

        documento.Components!.Schemas!["Pedido"].Properties!["campo"].Should().BeOfType<OpenApiSchemaReference>().Which.Reference.Id.Should().Be("Detalhe");
    }

    // O tipo registrado pode não ser usado em um documento: sem o componente, não há campo a conferir. O componente que o
    // documento tem, ao contrário, precisa publicar o campo marcado.
    [Fact(DisplayName = "O componente que o documento não tem é pulado")]
    public async Task ComponenteAusente_EPulado()
    {
        OpenApiDocument documento = new() { Components = new OpenApiComponents { Schemas = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal) } };

        Func<Task> transformar = () => TransformarAsync(documento);

        await transformar.Should().NotThrowAsync();
    }

    [Fact(DisplayName = "O componente presente sem a propriedade registrada falha a geração, dizendo o componente e o campo")]
    public async Task ComponenteSemAPropriedade_FalhaDizendoOComponenteEOCampo()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Type = JsonSchemaType.String });
        documento.Components!.Schemas!["Pedido"] = new OpenApiSchema { Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal) };

        Func<Task> transformar = () => TransformarAsync(documento);

        (await transformar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("'campo'").And.Contain("'Pedido'");
    }

    [Fact(DisplayName = "O objeto que passou a ser inline e aceita nulo falha a geração")]
    public async Task ObjetoInlineQueAceitaNulo_Falha()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Type = JsonSchemaType.Object | JsonSchemaType.Null });

        Func<Task> transformar = () => TransformarAsync(documento);

        (await transformar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("'campo'").And.Contain("'Pedido'");
    }

    [Fact(DisplayName = "O nulo em alternativa aninhada falha a geração")]
    public async Task NuloEmAlternativaAninhada_Falha()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema
        {
            OneOf = [new OpenApiSchema { AnyOf = [Nulo(), new OpenApiSchemaReference("Detalhe")] }, new OpenApiSchemaReference("Outro")],
        });

        Func<Task> transformar = () => TransformarAsync(documento);

        (await transformar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("'campo'");
    }

    [Fact(DisplayName = "O nulo em allOf falha a geração")]
    public async Task NuloEmAllOf_Falha()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { AllOf = [new OpenApiSchemaReference("Detalhe"), Nulo()] });

        Func<Task> transformar = () => TransformarAsync(documento);

        await transformar.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "O ramo que outro campo compartilha não recebe a descrição do campo marcado")]
    public async Task RamoCompartilhado_NaoRecebeADescricaoDoCampoMarcado()
    {
        OpenApiSchemaReference compartilhado = new("Detalhe");
        OpenApiSchema detalhe = new() { Type = JsonSchemaType.Object };
        OpenApiSchema outro = new() { OneOf = [Nulo(), compartilhado] };
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Description = "Os detalhes.", Title = "Título", OneOf = [Nulo(), compartilhado] });
        documento.Components!.Schemas!["Detalhe"] = detalhe;
        documento.Components.Schemas["Pedido"].Properties!["outro"] = outro;

        await TransformarAsync(documento);

        ConferirRamoCompartilhado(documento, compartilhado, outro, detalhe);
    }

    private static void ConferirRamoCompartilhado(
        OpenApiDocument documento, OpenApiSchemaReference compartilhado, OpenApiSchema outro, OpenApiSchema detalhe)
    {
        IDictionary<string, IOpenApiSchema> propriedades = documento.Components!.Schemas!["Pedido"].Properties!;
        propriedades["campo"].Description.Should().Be("Os detalhes.");
        propriedades["campo"].Title.Should().Be("Título");
        propriedades["campo"].Should().NotBeSameAs(compartilhado);
        compartilhado.Description.Should().BeNull();
        propriedades["outro"].Should().BeSameAs(outro);
        outro.OneOf.Should().HaveCount(2).And.Contain(compartilhado);
        detalhe.Description.Should().BeNull();
    }

    [Fact(DisplayName = "As anotações do campo marcado passam para a cópia do ramo inline")]
    public async Task RamoInline_RecebeAsAnotacoesNumaCopia()
    {
        OpenApiSchema ramo = new() { Type = JsonSchemaType.Object };
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Description = "Os detalhes.", Deprecated = true, OneOf = [Nulo(), ramo] });

        await TransformarAsync(documento);

        IOpenApiSchema campo = documento.Components!.Schemas!["Pedido"].Properties!["campo"];
        campo.Should().NotBeSameAs(ramo);
        campo.Description.Should().Be("Os detalhes.");
        campo.Deprecated.Should().BeTrue();
        ramo.Description.Should().BeNull();
        ramo.Deprecated.Should().BeFalse();
    }

    [Fact(DisplayName = "O campo marcado que a serialização pode omitir continua em required")]
    public async Task CampoOmitivelMarcado_VoltaARequired()
    {
        DocumentoPublicado documento = await DocumentoComOmissao.Value;

        documento.Componente(nameof(PedidoComOmissao)).Campo("required").Textos().Should().Contain("omitivel");
    }

    // Os documentos reais (todos os campos marcados e o diff de contracts/) ficam por conta dos testes de contrato.
    [Fact(DisplayName = "Registrar e transformar documentos ao mesmo tempo dá o mesmo resultado")]
    public async Task GeracaoConcorrente_DaOMesmoResultado()
    {
        CamposObrigatoriosNoContrato obrigatorios = new(new NomesDosComponentes());
        Parallel.For(0, 32, _ => obrigatorios.Registrar(TipoDe(typeof(Pedido)), "campo"));

        string[] resultados = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(async () =>
        {
            OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Description = "d", OneOf = [Nulo(), new OpenApiSchemaReference("Detalhe")] });
            await obrigatorios.TransformAsync(documento, ContextoDoDocumento(), CancellationToken.None);

            return $"{documento.Components!.Schemas!["Pedido"].Properties!["campo"].Description}|{documento.Components.Schemas["Pedido"].Properties!["campo"].OneOf?.Count}";
        })));

        resultados.Should().OnlyContain(resultado => resultado == "d|");
    }

    [Fact(DisplayName = "Gerar o documento outra vez dá o mesmo resultado")]
    public async Task GeracaoRepetida_DaOMesmoResultado()
    {
        (DocumentoPublicado primeira, DocumentoPublicado segunda) = await GeradorDeDocumentoDeTeste.GerarDuasVezesAsync(static app =>
            app.MapPost("/pedidos", (PedidoComMarcas pedido) => pedido));

        segunda.Propriedade(Componente, "objeto").ToJsonString().Should().Be(primeira.Propriedade(Componente, "objeto").ToJsonString());
        segunda.Componente(Componente).Campo("required").ToJsonString().Should().Be(primeira.Componente(Componente).Campo("required").ToJsonString());
    }

    [Fact(DisplayName = "O campo marcado que ainda aceita nulo falha a geração, dizendo o componente e o campo")]
    public async Task CampoMarcadoQueAindaAceitaNulo_FalhaDizendoOComponenteEOCampo()
    {
        OpenApiDocument documento = DocumentoComCampo(new OpenApiSchema { Type = JsonSchemaType.String | JsonSchemaType.Null });

        Func<Task> transformar = () => TransformarAsync(documento);

        (await transformar.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Contain("'campo'").And.Contain("'Pedido'");
    }

    private static Task TransformarAsync(OpenApiDocument documento)
    {
        CamposObrigatoriosNoContrato obrigatorios = new(new NomesDosComponentes());
        obrigatorios.Registrar(TipoDe(typeof(Pedido)), "campo");

        return obrigatorios.TransformAsync(documento, ContextoDoDocumento(), CancellationToken.None);
    }

    private static OpenApiDocumentTransformerContext ContextoDoDocumento() => new()
    {
        DocumentName = "t",
        ApplicationServices = null!,
        DescriptionGroups = [],
    };

    private static OpenApiDocument DocumentoComCampo(IOpenApiSchema campo) => new()
    {
        Components = new OpenApiComponents
        {
            Schemas = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal)
            {
                ["Pedido"] = new OpenApiSchema { Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal) { ["campo"] = campo } },
            },
        },
    };

    private static OpenApiSchema Nulo() => new() { Type = JsonSchemaType.Null };

    private static JsonTypeInfo TipoDe(Type tipo) => new DefaultJsonTypeInfoResolver().GetTypeInfo(tipo, JsonSerializerOptions.Web)!;

    private static OpenApiSchemaTransformerContext ContextoDoTipo(Type tipo) => new()
    {
        DocumentName = "t",
        JsonTypeInfo = TipoDe(tipo),
        JsonPropertyInfo = null,
        ParameterDescription = null,
        ApplicationServices = null!,
    };

    private static OpenApiSchemaTransformerContext ContextoDaPropriedade(Type pai, string nome)
    {
        JsonPropertyInfo propriedade = TipoDe(pai).Properties.Single(p => p.Name == nome);

        return new()
        {
            DocumentName = "t",
            JsonTypeInfo = TipoDe(propriedade.PropertyType),
            JsonPropertyInfo = propriedade,
            ParameterDescription = null,
            ApplicationServices = null!,
        };
    }

    private static bool AceitaNulo(JsonNode campo) =>
        TipoAceitaNulo(campo["type"]) || new[] { "oneOf", "anyOf" }.Any(chave => campo[chave] is JsonArray alternativas
            && alternativas.Any(alternativa => alternativa is not null && TipoAceitaNulo(alternativa["type"])));

    private static bool TipoAceitaNulo(JsonNode? tipo) => tipo switch
    {
        JsonArray lista => lista.Any(item => item?.GetValue<string>() == "null"),
        null => false,
        _ => tipo.GetValue<string>() == "null",
    };

    public sealed class Pedido;

    public enum SituacaoDoPedido
    {
        Aberto,
        Fechado,
    }

    public sealed class DetalheDoPedido
    {
        public string Resumo { get; init; } = "";
    }

    public sealed class PedidoComOmissao
    {
        [ObrigatorioNoContrato, JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Omitivel { get; init; }
    }

    public sealed class PedidoComMarcas
    {
        [ObrigatorioNoContrato, Description("Os detalhes do pedido.")]
        public DetalheDoPedido? Objeto { get; init; }

        public DetalheDoPedido? ObjetoOpcional { get; init; }

        [ObrigatorioNoContrato]
        public string? Texto { get; init; }

        [ObrigatorioNoContrato]
        public IReadOnlyList<string>? Lista { get; init; }

        [ObrigatorioNoContrato]
        public bool? SimOuNao { get; init; }

        [ObrigatorioNoContrato]
        public SituacaoDoPedido? Situacao { get; init; }

        [ObrigatorioNoContrato]
        public DateTimeOffset? Instante { get; init; }
    }
}
