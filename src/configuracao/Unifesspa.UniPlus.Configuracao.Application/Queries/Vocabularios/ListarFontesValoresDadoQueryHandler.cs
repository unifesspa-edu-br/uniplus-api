namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Lista os códigos e rótulos de FonteValoresDado.</summary>
public static class ListarFontesValoresDadoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<FonteValoresDado>> Handle(ListarFontesValoresDadoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<FonteValoresDado>.Valores().Select(CodigoComRotulo<FonteValoresDado>.De)];
    }
}
