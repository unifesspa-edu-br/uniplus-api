namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using System.Collections.Generic;
using System.Linq;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Todas as causas do enum, na ordem em que ele as declara, que é a ordem em que a conferência do cálculo as informa.</summary>
public static class ListarCausasDaPendenciaDoCalculoQueryHandler
{
    public static IReadOnlyList<CodigoComDescricao<CausaDaPendenciaDoCalculo>> Handle(ListarCausasDaPendenciaDoCalculoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return [.. CatalogoDe<CausaDaPendenciaDoCalculo>.Valores().Select(CodigoComDescricao<CausaDaPendenciaDoCalculo>.De)];
    }
}
