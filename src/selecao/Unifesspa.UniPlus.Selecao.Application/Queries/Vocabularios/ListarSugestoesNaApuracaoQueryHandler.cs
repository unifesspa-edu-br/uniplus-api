namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Oferece as sugestões na apuração.</summary>
public static class ListarSugestoesNaApuracaoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<SugestaoNaApuracao>> Handle(ListarSugestoesNaApuracaoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<SugestaoNaApuracao>.Valores().Select(CodigoComRotulo<SugestaoNaApuracao>.De)];
    }
}
