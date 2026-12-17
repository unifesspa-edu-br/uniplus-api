namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

/// <summary>
/// Escreve o <c>requestBody</c> <c>application/json</c> obrigatório das actions marcadas com <see cref="CorpoJsonAttribute"/>:
/// uma referência ao componente já publicado ou o esquema do tipo .NET que descreve o corpo.
/// </summary>
public sealed class CorpoJsonOperationTransformer : IOpenApiOperationTransformer
{
    private const string MediaType = "application/json";

    public async Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);

        CorpoJsonAttribute? corpo = context.Description.ActionDescriptor.EndpointMetadata
            .OfType<CorpoJsonAttribute>()
            .FirstOrDefault();
        if (corpo is not null)
        {
            operation.RequestBody = await RequestBodyDeAsync(corpo, context, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<OpenApiRequestBody> RequestBodyDeAsync(
        CorpoJsonAttribute corpo, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        IOpenApiSchema esquema = await EsquemaDoCorpoAsync(corpo, context, cancellationToken).ConfigureAwait(false);

        return new OpenApiRequestBody
        {
            Required = true,
            Content = new Dictionary<string, OpenApiMediaType>(StringComparer.Ordinal)
            {
                [MediaType] = new OpenApiMediaType { Schema = esquema },
            },
        };
    }

    private static async Task<IOpenApiSchema> EsquemaDoCorpoAsync(
        CorpoJsonAttribute corpo, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        if (corpo.Tipo is { } tipo)
        {
            return await context.GetOrCreateSchemaAsync(tipo, parameterDescription: null, cancellationToken).ConfigureAwait(false);
        }

        return new OpenApiSchemaReference(corpo.Componente ?? string.Empty, context.Document);
    }
}
