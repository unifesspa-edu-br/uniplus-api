namespace Unifesspa.UniPlus.Configuracao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Lista os códigos e rótulos de OrigemDado.</summary>
public static class ListarOrigensDadoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<OrigemDado>> Handle(ListarOrigensDadoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<OrigemDado>.Valores().Select(CodigoComRotulo<OrigemDado>.De)];
    }
}
