namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Todas as situações do enum, na ordem em que ele as declara, que é a ordem em que se aplicam.</summary>
public static class ListarSituacoesNoCursoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<SituacaoNoCurso>> Handle(ListarSituacoesNoCursoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<SituacaoNoCurso>.Valores().Select(CodigoComRotulo<SituacaoNoCurso>.De)];
    }
}
