namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using System.Collections.Generic;
using System.Linq;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Lista as subclassificações da análise documental na ordem de declaração.</summary>
public static class ListarSubclassificacoesDaAnaliseDocumentalQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<SubclassificacaoDaAnaliseDocumental>> Handle(
        ListarSubclassificacoesDaAnaliseDocumentalQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return [.. CatalogoDe<SubclassificacaoDaAnaliseDocumental>.Valores().Select(CodigoComRotulo<SubclassificacaoDaAnaliseDocumental>.De)];
    }
}
