namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A regra de <see cref="ObrigatorioNoContratoAttribute"/> no schema: o objeto que contém o campo marcado o lista em
/// <c>required</c>, e o campo sai sem o nulo do tipo. O nulo que o gerador monta como alternativa, para o campo cujo tipo é um
/// objeto, só existe depois dos transformers de schema; por isso o campo fica registrado em <see cref="CamposObrigatoriosNoContrato"/>,
/// que o retira do documento pronto. Roda depois de <see cref="UniPlusSchemaTransformer"/>, que retira de <c>required</c> o
/// que a serialização pode omitir.
/// </summary>
internal sealed class ObrigatorioNoContratoSchemaTransformer : IOpenApiSchemaTransformer
{
    private readonly CamposObrigatoriosNoContrato _obrigatorios;

    public ObrigatorioNoContratoSchemaTransformer(CamposObrigatoriosNoContrato obrigatorios)
    {
        ArgumentNullException.ThrowIfNull(obrigatorios);

        _obrigatorios = obrigatorios;
    }

    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(context);

        if (context.JsonTypeInfo.Kind == JsonTypeInfoKind.Object)
        {
            ExigirOsCamposMarcados(schema, context.JsonTypeInfo);
        }

        if (context.JsonPropertyInfo is { } propriedade && UniPlusSchemaTransformer.TemAtributo<ObrigatorioNoContratoAttribute>(propriedade))
        {
            schema.Type &= ~JsonSchemaType.Null;
        }

        return Task.CompletedTask;
    }

    private void ExigirOsCamposMarcados(OpenApiSchema schema, JsonTypeInfo tipo)
    {
        foreach (JsonPropertyInfo propriedade in tipo.Properties.Where(UniPlusSchemaTransformer.TemAtributo<ObrigatorioNoContratoAttribute>))
        {
            (schema.Required ??= new HashSet<string>(StringComparer.Ordinal)).Add(propriedade.Name);
            _obrigatorios.Registrar(tipo, propriedade.Name);
        }
    }
}
