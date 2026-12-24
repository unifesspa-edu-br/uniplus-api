namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// O campo de pedido ou o parâmetro de consulta marcado com <see cref="AceitaCodigosDeAttribute{TEnum}"/>: os enums cujos
/// códigos ele aceita e se ele é um texto ou uma coleção de textos.
/// </summary>
internal sealed class CampoQueAceitaCodigos
{
    private CampoQueAceitaCodigos(IReadOnlyList<Type> enumsDoCampo, bool ehColecao)
    {
        Enums = enumsDoCampo;
        EhColecao = ehColecao;
    }

    /// <summary>Os enums do campo, em ordem de nome, para o contrato não depender da ordem em que a reflexão os lê.</summary>
    public IReadOnlyList<Type> Enums { get; }

    public bool EhColecao { get; }

    /// <summary>O <c>codigo</c> da resposta, que é um texto com os códigos do enum.</summary>
    public static CampoQueAceitaCodigos DoCodigoDe(Type enumDeContrato)
    {
        ArgumentNullException.ThrowIfNull(enumDeContrato);

        return new CampoQueAceitaCodigos([enumDeContrato], ehColecao: false);
    }

    /// <summary>A propriedade que declara o atributo, ou nada se ela não o declara.</summary>
    /// <exception cref="InvalidOperationException">A propriedade não é texto nem coleção de texto.</exception>
    public static CampoQueAceitaCodigos? De(JsonPropertyInfo propriedade)
    {
        ArgumentNullException.ThrowIfNull(propriedade);

        return EnumsDosAtributos(AtributosDa(propriedade)) is { Count: > 0 } enumsDoCampo
            ? Criar($"{propriedade.DeclaringType.Name}.{propriedade.Name}", propriedade.PropertyType, enumsDoCampo)
            : null;
    }

    /// <summary>O parâmetro que declara o atributo, ou nada se ele não o declara.</summary>
    /// <param name="parametro">O parâmetro descrito pelo ApiExplorer.</param>
    /// <param name="operacao">A operação do parâmetro, para a mensagem de erro.</param>
    /// <exception cref="InvalidOperationException">O parâmetro não é texto nem coleção de texto.</exception>
    public static CampoQueAceitaCodigos? De(ApiParameterDescription parametro, string operacao)
    {
        ArgumentNullException.ThrowIfNull(parametro);

        return EnumsDosAtributos(AtributosDo(parametro)) is { Count: > 0 } enumsDoCampo
            ? Criar($"{operacao}, parâmetro {parametro.Name}", parametro.Type, enumsDoCampo)
            : null;
    }

    private static CampoQueAceitaCodigos Criar(string nome, Type tipo, IReadOnlyList<Type> enumsDoCampo)
    {
        bool ehColecao = tipo != typeof(string) && ItemDaColecao(tipo) == typeof(string);

        if (tipo != typeof(string) && !ehColecao)
        {
            throw new InvalidOperationException(
                $"O campo {nome}, do tipo {tipo.Name}, declara AceitaCodigosDe<{enumsDoCampo[0].Name}>, que vale só para texto ou coleção de texto.");
        }

        if (enumsDoCampo.Count > 1)
        {
            ExigirQueAUniaoSirva(nome, ehColecao, enumsDoCampo);
        }

        return new CampoQueAceitaCodigos(enumsDoCampo, ehColecao);
    }

    // O contrato publica a união como oneOf, que exige conjuntos sem código em comum, e só o campo de texto a usa.
    private static void ExigirQueAUniaoSirva(string nome, bool ehColecao, IReadOnlyList<Type> enumsDoCampo)
    {
        if (ehColecao)
        {
            throw new InvalidOperationException($"O campo {nome} é uma coleção e declara mais de um AceitaCodigosDe, o que vale só para texto.");
        }

        string? repetido = enumsDoCampo
            .SelectMany(static e => EnumsDeContrato.Declarados(e).Select(static d => d.Codigo))
            .GroupBy(static codigo => codigo, StringComparer.Ordinal)
            .FirstOrDefault(static grupo => grupo.Count() > 1)?.Key;

        if (repetido is not null)
        {
            throw new InvalidOperationException($"O campo {nome} declara enums que repetem o código {repetido}.");
        }
    }

    // O parâmetro do construtor que o serializador liga à propriedade é o que carrega o atributo de um registro posicional;
    // outro construtor com um parâmetro de mesmo nome não conta.
    private static object[] AtributosDa(JsonPropertyInfo propriedade) =>
        [.. AtributosDe(propriedade.AttributeProvider), .. AtributosDe(propriedade.AssociatedParameter?.AttributeProvider)];

    private static object[] AtributosDe(ICustomAttributeProvider? provedor) => provedor?.GetCustomAttributes(inherit: true) ?? [];

    // O tipo de consulta com [FromQuery] chega ao ApiExplorer como um parâmetro por propriedade, que só o metadado do modelo
    // liga à propriedade do tipo; o parâmetro direto de uma ação ou de uma rota mínima tem o atributo no ParameterInfo.
    private static object[] AtributosDo(ApiParameterDescription parametro) =>
        parametro.ModelMetadata is { MetadataKind: ModelMetadataKind.Property, ContainerType: { } tipo, PropertyName: { } nome }
            ? AtributosDaPropriedadeDeConsulta(tipo, nome)
            : (parametro.ParameterDescriptor as IParameterInfoParameterDescriptor)?.ParameterInfo.GetCustomAttributes(inherit: true) ?? [];

    private static object[] AtributosDaPropriedadeDeConsulta(Type tipo, string nome)
    {
        object[] atributos = AtributosDe(tipo.GetProperty(nome));
        JsonPropertyInfo? propriedade = JsonSerializerOptions.Default.GetTypeInfo(tipo).Properties
            .FirstOrDefault(p => p.AttributeProvider is PropertyInfo info && info.Name == nome);
        return [.. atributos, .. AtributosDe(propriedade?.AssociatedParameter?.AttributeProvider)];
    }

    private static IReadOnlyList<Type> EnumsDosAtributos(IEnumerable<object> atributos) =>
        [.. atributos.OfType<IAceitaCodigosDe>().Select(static a => a.EnumDeContrato).Distinct().OrderBy(static e => e.Name, StringComparer.Ordinal)];

    private static Type? ItemDaColecao(Type tipo) =>
        tipo.IsArray
            ? tipo.GetElementType()
            : tipo.GetInterfaces().Prepend(tipo)
                .FirstOrDefault(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>))
                ?.GetGenericArguments()[0];
}
