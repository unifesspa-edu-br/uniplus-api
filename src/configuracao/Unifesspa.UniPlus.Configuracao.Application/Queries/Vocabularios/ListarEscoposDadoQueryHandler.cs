namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Lista os códigos e rótulos de EscopoDado.</summary>
public static class ListarEscoposDadoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<EscopoDado>> Handle(ListarEscoposDadoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<EscopoDado>.Valores().Select(CodigoComRotulo<EscopoDado>.De)];
    }
}
