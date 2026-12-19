namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Oferece os motivos da indicação da nota.</summary>
public static class ListarMotivosDaIndicacaoDaNotaQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<MotivoDaIndicacaoDaNota>> Handle(ListarMotivosDaIndicacaoDaNotaQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<MotivoDaIndicacaoDaNota>.Valores().Select(CodigoComRotulo<MotivoDaIndicacaoDaNota>.De)];
    }
}
