namespace Unifesspa.UniPlus.Selecao.Application.Queries.Vocabularios;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;

/// <summary>Oferece as situações do parecer na apuração.</summary>
public static class ListarSituacoesDoParecerNaApuracaoQueryHandler
{
    public static IReadOnlyList<CodigoComRotulo<SituacaoDoParecerNaApuracao>> Handle(ListarSituacoesDoParecerNaApuracaoQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        return [.. CatalogoDe<SituacaoDoParecerNaApuracao>.Valores().Select(CodigoComRotulo<SituacaoDoParecerNaApuracao>.De)];
    }
}
