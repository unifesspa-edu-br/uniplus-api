namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class LugaresDaAnaliseDocumentalDoItem
{
    internal static HashSet<LugarDaDecisao> De(ConfiguracaoPublicada configuracao, Guid versaoId, PreliminarConsolidado item) =>
        [.. item.BancasDeMeritoIds.Select(id => BancaNaVersaoPublicada.Achar(configuracao, versaoId, id))
            .Where(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental))
            .Select(static banca => banca.Lugar)];
}
