namespace Unifesspa.UniPlus.Selecao.Application.Services.ClassificacaoPelaBanca;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A fase e as etapas dela em que a classificação é decidida.</summary>
internal static class LugaresDaClassificacaoNaFase
{
    /// <returns>Os lugares, a fase primeiro.</returns>
    internal static IReadOnlyList<LugarDaDecisao> Todos(Guid tipoFaseOrigemId, ConfiguracaoPublicada configuracao)
    {
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyCollection<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        LugaresDaDecisao declarados = LugaresDaDecisao.Das(fases, etapas);
        return
        [
            .. etapas.Select(static etapa => LugarDaDecisao.DaEtapa(etapa.Id)).Prepend(LugarDaDecisao.DaFase(tipoFaseOrigemId))
                .Where(lugar => declarados.Declara(lugar, TipoMotivoDeDecisao.Classificacao)
                    && FaseDoLugar(lugar, fases, etapas) == tipoFaseOrigemId),
        ];
    }

    /// <returns>O lugar do item do edital; nulo quando o item não é de um resultado da classificação nesta fase.</returns>
    internal static LugarDaDecisao? DoItem(string itemDoEdital, Guid tipoFaseOrigemId, ConfiguracaoPublicada configuracao)
    {
        IReadOnlyCollection<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        IReadOnlyCollection<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas;
        return LugarDaDecisao.DoItemDoEdital(itemDoEdital) is { } lugar
            && LugaresDaDecisao.Das(fases, etapas).Declara(lugar, TipoMotivoDeDecisao.Classificacao)
            && FaseDoLugar(lugar, fases, etapas) == tipoFaseOrigemId
                ? lugar
                : null;
    }

    private static Guid? FaseDoLugar(LugarDaDecisao lugar, IReadOnlyCollection<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas)
    {
        if (lugar.EtapaProcessoId is not { } etapaId)
            return lugar.TipoFaseOrigemId;
        string? codigoDaFase = etapas.FirstOrDefault(etapa => etapa.Id == etapaId)?.FaseCodigo;
        return fases.FirstOrDefault(fase => string.Equals(fase.Codigo, codigoDaFase, StringComparison.Ordinal))?.TipoFaseOrigemId;
    }
}
