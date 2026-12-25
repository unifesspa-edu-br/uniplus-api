namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os formulários cujas respostas a banca de uma etapa usa: os da fase da etapa, que é a da chamada, e os que os alcançam (ADR-0171).
/// </summary>
internal static class FormulariosAlcancadosPelaEtapa
{
    /// <returns>Os códigos dos formulários, enviados ou não.</returns>
    internal static IReadOnlySet<string> De(ConfiguracaoPublicada configuracao, Guid etapaId)
    {
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == etapaId);
        IReadOnlyList<FaseCronograma> fases = configuracao.Cronograma.CronogramaFases;
        return fases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(fase => configuracao.Coleta.FormulariosDeclarados.Where(formulario =>
                formulario.FaseId == fase.Id || AlcanceDasRespostas.Alcanca(new PontoDeUso(fase, null), formulario, fases)))
            .Select(static formulario => formulario.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
    }

    /// <returns>Os códigos dos formulários obrigatórios da fase da etapa, enviados ou não.</returns>
    internal static IReadOnlySet<string> ObrigatoriosDaFase(ConfiguracaoPublicada configuracao, Guid etapaId)
    {
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas.Single(etapa => etapa.Id == etapaId);
        return configuracao.Cronograma.CronogramaFases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .SelectMany(fase => configuracao.Coleta.ObrigatoriosDaFase(fase.Id))
            .Select(static formulario => formulario.Codigo.Valor).ToHashSet(StringComparer.Ordinal);
    }
}
