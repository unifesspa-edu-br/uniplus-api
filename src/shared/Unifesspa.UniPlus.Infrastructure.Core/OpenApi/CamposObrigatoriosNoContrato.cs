namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using System.Collections.Concurrent;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

/// <summary>
/// Os campos marcados como obrigatórios no contrato de um documento OpenAPI, que o documento pronto publica sem aceitar nulo.
/// O gerador monta a alternativa "nulo ou referência" do campo de objeto depois dos transformers de schema, ao resolver as
/// referências, e só um transformer de documento a alcança. Um objeto por documento. Se o campo marcado ainda aceitar nulo ao
/// final, a geração falha em vez de publicar um contrato que diz o contrário da regra.
/// </summary>
internal sealed class CamposObrigatoriosNoContrato : IOpenApiDocumentTransformer
{
    private readonly NomesDosComponentes _nomes;
    private readonly ConcurrentDictionary<(string Componente, string Propriedade), byte> _campos = new();

    public CamposObrigatoriosNoContrato(NomesDosComponentes nomes)
    {
        ArgumentNullException.ThrowIfNull(nomes);

        _nomes = nomes;
    }

    /// <summary>Registra a propriedade do tipo, que o gerador publica como componente, que o contrato publica sem aceitar nulo.</summary>
    public void Registrar(JsonTypeInfo tipo, string propriedade)
    {
        if (_nomes.Nome(tipo) is { } componente)
        {
            _campos.TryAdd((componente, propriedade), 0);
        }
    }

    /// <summary>
    /// O componente registrado que o documento não tem é ignorado: o tipo pode não ser usado nesse documento. O componente que o
    /// documento tem precisa publicar o campo, e o campo precisa sair sem aceitar nulo.
    /// </summary>
    /// <exception cref="InvalidOperationException">Um campo marcado não existe no componente ou ainda aceita nulo.</exception>
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);

        foreach ((string componente, string propriedade) in _campos.Keys.Order())
        {
            if (document.Components?.Schemas is { } schemas && schemas.TryGetValue(componente, out IOpenApiSchema? dono))
            {
                RetirarONulo(dono, componente, propriedade);
            }
        }

        return Task.CompletedTask;
    }

    private static void RetirarONulo(IOpenApiSchema dono, string componente, string propriedade)
    {
        IDictionary<string, IOpenApiSchema>? propriedades = (dono as OpenApiSchema)?.Properties;

        if (propriedades is null || !propriedades.TryGetValue(propriedade, out IOpenApiSchema? campo))
        {
            throw new InvalidOperationException(
                $"O campo '{propriedade}' do componente '{componente}' do documento OpenAPI é obrigatório no contrato, mas o componente não o publica.");
        }

        propriedades[propriedade] = SemNulo(campo);
        ExigirQueNaoAceiteNulo(propriedades[propriedade], componente, propriedade);
    }

    private static void ExigirQueNaoAceiteNulo(IOpenApiSchema campo, string componente, string propriedade)
    {
        if (AceitaNulo(campo))
        {
            throw new InvalidOperationException(
                $"O campo '{propriedade}' do componente '{componente}' do documento OpenAPI é obrigatório no contrato e ainda aceita nulo.");
        }
    }

    private static IOpenApiSchema SemNulo(IOpenApiSchema campo)
    {
        IList<IOpenApiSchema>? alternativas = NuloMaisUmRamo(campo.OneOf) ? campo.OneOf : NuloMaisUmRamo(campo.AnyOf) ? campo.AnyOf : null;

        return alternativas is null
            ? campo
            : ComAnotacoesDe(Copia(alternativas.Single(static alternativa => !EhNulo(alternativa))), campo);
    }

    private static bool NuloMaisUmRamo(IList<IOpenApiSchema>? alternativas) =>
        alternativas is { Count: 2 } && alternativas.Count(EhNulo) == 1;

    // O ramo pode ser o mesmo objeto que outro campo ou o componente usam: a descrição do campo vai numa cópia.
    private static IOpenApiSchema Copia(IOpenApiSchema ramo) => ramo switch
    {
        OpenApiSchemaReference referencia => referencia.CreateShallowCopy(),
        OpenApiSchema schema => schema.CreateShallowCopy(),
        _ => ramo,
    };

    private static IOpenApiSchema ComAnotacoesDe(IOpenApiSchema ramo, IOpenApiSchema campo)
    {
        switch (ramo)
        {
            case OpenApiSchemaReference referencia:
                referencia.Description ??= campo.Description;
                referencia.Title ??= campo.Title;
                break;
            case OpenApiSchema schema:
                schema.Description ??= campo.Description;
                schema.Title ??= campo.Title;
                AnotarSchema(schema, campo);
                break;
        }

        return ramo;
    }

    private static void AnotarSchema(OpenApiSchema schema, IOpenApiSchema campo)
    {
        schema.Deprecated |= campo.Deprecated;
        schema.Examples ??= campo.Examples;
        schema.Extensions = Unir(schema.Extensions, campo.Extensions);
    }

    private static IDictionary<string, IOpenApiExtension>? Unir(IDictionary<string, IOpenApiExtension>? doRamo, IDictionary<string, IOpenApiExtension>? doCampo)
    {
        if (doCampo is not { Count: > 0 })
        {
            return doRamo;
        }

        Dictionary<string, IOpenApiExtension> unidas = new(doCampo, StringComparer.Ordinal);

        foreach ((string chave, IOpenApiExtension extensao) in doRamo ?? new Dictionary<string, IOpenApiExtension>(StringComparer.Ordinal))
        {
            unidas[chave] = extensao;
        }

        return unidas;
    }

    private static bool AceitaNulo(IOpenApiSchema campo) =>
        AceitaNulo(campo, new HashSet<IOpenApiSchema>(ReferenceEqualityComparer.Instance));

    private static bool AceitaNulo(IOpenApiSchema schema, HashSet<IOpenApiSchema> visitados) =>
        visitados.Add(schema)
        && (EhNulo(schema) || (schema.OneOf ?? []).Concat(schema.AnyOf ?? []).Concat(schema.AllOf ?? []).Any(alternativa => AceitaNulo(alternativa, visitados)));

    private static bool EhNulo(IOpenApiSchema schema) => schema.Type is { } tipo && tipo.HasFlag(JsonSchemaType.Null);
}
