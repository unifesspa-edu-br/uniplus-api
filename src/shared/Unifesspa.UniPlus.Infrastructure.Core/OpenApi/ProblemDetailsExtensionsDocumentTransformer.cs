namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using Errors;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

/// <summary>
/// Declara no schema <c>ProblemDetails</c> as propriedades que a resposta carrega
/// por <c>ProblemDetails.Extensions</c>.
/// <para>
/// Um schema transformer não alcança essas propriedades: elas não têm
/// <c>JsonPropertyInfo</c> nomeado — chegam pelo dicionário de extensões, que o
/// gerador descreve como <c>additionalProperties</c> e não como membro. Daí a
/// declaração ser de documento, sobre o schema já emitido.
/// </para>
/// <para>
/// Cobre <c>retryable</c>, que a ADR-0134 usa para distinguir o conflito que
/// vale repetir daquele que só muda de estado por outra ação. Sem a declaração o
/// campo sai na resposta e não existe no contrato: quem gera cliente tipado a
/// partir do spec não tem propriedade para consultar, que é o oposto do que a
/// decisão promete.
/// </para>
/// <para>
/// Cobre também <c>errors</c>, a lista das violações da ADR-0023, com o campo, o código, a
/// mensagem, o endereço da página do erro e os identificadores dos itens de lista que o campo atravessa.
/// </para>
/// <para>
/// Cobre ainda <c>code</c> e <c>traceId</c>, que a ADR-0023 torna obrigatórios em toda resposta
/// de erro, inclusive na recusa de requisição inválida. Sem a declaração, quem gera cliente tipado
/// não encontra a chave estável de tratamento do erro nem o identificador que o liga ao registro
/// do servidor.
/// </para>
/// </summary>
public sealed class ProblemDetailsExtensionsDocumentTransformer : IOpenApiDocumentTransformer
{
    private static readonly string[] NomesDosIndices = ["linha", "coluna"];

    private const string ProblemDetailsSchemaName = "ProblemDetails";
    private const string RetryablePropertyName = ResultExtensions.RetryableExtensionName;

    private const string RetryableDescription =
        "Presente e `true` quando o conflito descreve uma corrida que já passou: a mesma "
        + "requisição, repetida sem alteração, pode agora ser aceita. A ausência é o default "
        + "conservador do servidor — diz que o conflito não foi declarado retentável, não que "
        + "repetir esteja descartado; nesse caso vale a descrição da própria resposta.";

    private const string CodePropertyName = "code";
    private const string TraceIdPropertyName = "traceId";

    // Mesma forma da taxonomia da ADR-0023: namespace `uniplus.<modulo>.<razao>`, sem dígito,
    // hífen ou maiúscula.
    private const string CodePattern = @"^[a-z]+(\.[a-z_]+)+$";

    // O `trace-id` do W3C trace context: 32 caracteres hexadecimais em minúsculas.
    private const string TraceIdPattern = "^[0-9a-f]{32}$";

    private const string CodeDescription =
        "Identificador estável da causa do erro, no formato `uniplus.<módulo>.<razão>`. É a chave para "
        + "tratar o erro no cliente e para pedir suporte; o texto de `detail` pode mudar, o código não.";

    private const string TraceIdDescription =
        "Identificador do pedido, com 32 caracteres hexadecimais, o mesmo do rastreamento da requisição. "
        + "Quem pede suporte informa este valor para que o erro seja achado no registro do servidor.";

    private const string ErrorsPropertyName = "errors";

    private const string ErrorsDescription =
        "Uma entrada por violação, quando a resposta reúne mais de uma ou quando alguma aponta um campo. "
        + "A primeira é a que descreve a resposta inteira.";

    private const string FieldDescription =
        "O campo que a violação aponta, em notação de pontos e colchetes ou como ponteiro JSON quando o corpo é um documento. "
        + "Ausente quando a violação não é de campo.";

    private const string IdentificadoresDescription =
        "O identificador estável de cada item de lista que o campo atravessa, na ordem do caminho, para achar o item "
        + "mesmo depois de outra gravação mudar as posições. Ausente quando a violação não aponta item com identificador; "
        + "o identificador que já não existe não aponta outro item.";

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);

        AjustarPosicaoNosDiagnosticos(document);

        if (document.Components?.Schemas?.TryGetValue(ProblemDetailsSchemaName, out IOpenApiSchema? schema) != true
            || schema is not OpenApiSchema problemDetails)
        {
            return Task.CompletedTask;
        }

        DeclararAsExtensoes(problemDetails);

        return Task.CompletedTask;
    }

    // O gerador envolve referências anuláveis depois dos schema transformers. Na resposta,
    // a posição e a coluna nulas são omitidas; quando presentes, os índices começam em 1.
    private static void AjustarPosicaoNosDiagnosticos(OpenApiDocument document)
    {
        if (document.Components?.Schemas is not { } schemas)
        {
            return;
        }

        AjustarReferenciaDaPosicao(document, schemas);
        AjustarIndicesDaPosicao(schemas);
    }

    private static void AjustarReferenciaDaPosicao(OpenApiDocument document, IDictionary<string, IOpenApiSchema> schemas)
    {
        if (schemas.TryGetValue(nameof(ItemDeErroDeCampo), out IOpenApiSchema? item)
            && item is OpenApiSchema { Properties: { } propriedades })
        {
            propriedades["posicaoNoArquivo"] = new OpenApiSchemaReference(nameof(PosicaoNoArquivoNoFio), document);
        }

    }

    private static void AjustarIndicesDaPosicao(IDictionary<string, IOpenApiSchema> schemas)
    {
        if (schemas.TryGetValue(nameof(PosicaoNoArquivoNoFio), out IOpenApiSchema? posicao)
            && posicao is OpenApiSchema { Properties: { } indices })
        {
            foreach (OpenApiSchema indice in NomesDosIndices
                .Select(nome => indices[nome])
                .OfType<OpenApiSchema>())
            {
                indice.Type = JsonSchemaType.Integer;
                indice.Minimum = "1";
            }
        }
    }

    private static void DeclararAsExtensoes(OpenApiSchema problemDetails)
    {
        IDictionary<string, IOpenApiSchema> propriedades = problemDetails.Properties
            ??= new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal);

        DeclararCodeETraceId(propriedades);
        DeclararOpcionais(propriedades);
        ExigirCodeETraceId(problemDetails);
    }

    private static void DeclararCodeETraceId(IDictionary<string, IOpenApiSchema> propriedades)
    {
        propriedades[CodePropertyName] = TextoComPadrao(CodeDescription, CodePattern);
        propriedades[TraceIdPropertyName] = TextoComPadrao(TraceIdDescription, TraceIdPattern);
    }

    private static void ExigirCodeETraceId(OpenApiSchema problemDetails)
    {
        problemDetails.Required ??= new HashSet<string>(StringComparer.Ordinal);
        problemDetails.Required.Add(CodePropertyName);
        problemDetails.Required.Add(TraceIdPropertyName);
    }

    private static void DeclararOpcionais(IDictionary<string, IOpenApiSchema> propriedades)
    {
        // A propriedade só viaja quando é `true` (ResultExtensions grava a extensão
        // apenas nesse caso), então fica fora de `required`: cliente que a espera
        // sempre presente leria a ausência como erro de contrato.
        propriedades[RetryablePropertyName] = new OpenApiSchema
        {
            Type = JsonSchemaType.Boolean,
            Description = RetryableDescription,
        };

        propriedades[ErrorsPropertyName] = ErrosDeCampo();
    }

    private static OpenApiSchema TextoComPadrao(string descricao, string padrao) => new()
    {
        Type = JsonSchemaType.String,
        Description = descricao,
        Pattern = padrao,
    };

    private static OpenApiSchema ErrosDeCampo() => new()
    {
        Type = JsonSchemaType.Array,
        Description = ErrorsDescription,
        Items = ItemDeErro(),
    };

    private static OpenApiSchema ItemDeErro() => new()
    {
        Type = JsonSchemaType.Object,
        Required = new HashSet<string>(["code", "message", "type"], StringComparer.Ordinal),
        Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal)
        {
            ["field"] = Texto(FieldDescription),
            ["code"] = Texto("O código publicado do erro."),
            ["message"] = Texto("A mensagem do erro, que nunca repete o valor recusado."),
            ["type"] = Texto("O endereço da página que explica o erro de `code`."),
            ["identificadores"] = Identificadores(),
            ["posicaoNoArquivo"] = PosicaoNoArquivo(),
        },
    };

    private static OpenApiSchema Texto(string descricao) => new() { Type = JsonSchemaType.String, Description = descricao };

    private static OpenApiSchema PosicaoNoArquivo() => new()
    {
        Type = JsonSchemaType.Object,
        Description = "Posição da causa no arquivo ou no texto enviado, sem o conteúdo; ausente quando não há posição.",
        Required = new HashSet<string>(["linha"], StringComparer.Ordinal),
        Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal)
        {
            ["linha"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1", Description = "Linha do arquivo ou do texto, começando em 1." },
            ["coluna"] = new OpenApiSchema { Type = JsonSchemaType.Integer, Minimum = "1", Description = "Coluna, começando em 1; ausente para causa da linha inteira." },
        },
    };

    private static OpenApiSchema Identificadores() => new()
    {
        Type = JsonSchemaType.Array,
        Description = IdentificadoresDescription,
        Items = new OpenApiSchema
        {
            Type = JsonSchemaType.Object,
            Required = new HashSet<string>(["lista", "identificador"], StringComparer.Ordinal),
            Properties = new Dictionary<string, IOpenApiSchema>(StringComparer.Ordinal)
            {
                ["lista"] = Texto("O nome da lista, como aparece no caminho do campo."),
                ["identificador"] = Texto("O identificador estável do item: o código do tipo de fase, o código do formulário ou um identificador opaco; nunca dado pessoal."),
            },
        },
    };
}
