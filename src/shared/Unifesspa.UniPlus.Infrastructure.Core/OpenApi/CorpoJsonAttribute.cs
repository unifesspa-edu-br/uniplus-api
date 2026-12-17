namespace Unifesspa.UniPlus.Infrastructure.Core.OpenApi;

/// <summary>
/// Declara no contrato o corpo <c>application/json</c> de uma action que lê o corpo à mão, sem parâmetro de binding: o MVC
/// só descreve o corpo a partir de um parâmetro <c>[FromBody]</c>. O formato do corpo é o de um componente do documento
/// OpenAPI que o módulo publica a partir do JSON Schema, ou o de um tipo .NET que o próprio gerador do contrato descreve.
/// Nos dois casos o contrato marca o corpo como obrigatório, e o cliente gerado o tipa.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CorpoJsonAttribute : Attribute
{
    /// <summary>Descreve o corpo pelo componente já publicado no documento, que o contrato referencia.</summary>
    /// <param name="componente">O nome do componente (<c>components/schemas</c>) que descreve o corpo.</param>
    public CorpoJsonAttribute(string componente)
    {
        Componente = componente;
    }

    /// <summary>Descreve o corpo pelo tipo .NET, cujo esquema o gerador do contrato monta e publica.</summary>
    /// <param name="tipo">O tipo que representa o documento do corpo.</param>
    public CorpoJsonAttribute(Type tipo)
    {
        ArgumentNullException.ThrowIfNull(tipo);

        Tipo = tipo;
    }

    /// <summary>O componente já publicado que descreve o corpo; vazio quando o corpo é descrito por um tipo.</summary>
    public string? Componente { get; }

    /// <summary>O tipo .NET que descreve o corpo; vazio quando o corpo é descrito por um componente.</summary>
    public Type? Tipo { get; }
}
