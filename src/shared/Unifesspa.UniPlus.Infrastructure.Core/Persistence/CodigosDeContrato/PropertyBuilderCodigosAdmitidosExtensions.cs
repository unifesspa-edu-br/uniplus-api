namespace Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;

using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Restringe os códigos descritos no comentário da coluna.</summary>
public static class PropertyBuilderCodigosAdmitidosExtensions
{
    private const string Anotacao = "UniPlus:CodigosAdmitidos";

    /// <summary>Informa os valores admitidos para o comentário da coluna.</summary>
    public static PropertyBuilder<TEnum?> AdmiteSomente<TEnum>(
        this PropertyBuilder<TEnum?> propriedade, IEnumerable<TEnum> valores)
        where TEnum : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(propriedade);
        ArgumentNullException.ThrowIfNull(valores);
        propriedade.HasAnnotation(Anotacao, string.Join(",", valores.Select(static valor => valor.Codigo())));
        return propriedade;
    }

    internal static string[]? LerCodigos(IMutableProperty propriedade) =>
        (propriedade.FindAnnotation(Anotacao)?.Value as string)?.Split(',');
}
