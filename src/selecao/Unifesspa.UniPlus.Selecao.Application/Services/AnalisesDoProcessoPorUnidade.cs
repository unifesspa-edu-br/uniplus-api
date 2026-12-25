namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma fase publicada e as análises com bancas dela.</summary>
internal sealed record FaseComAnalises(FaseCronograma Fase, AnalisesDaFasePorUnidade PorUnidade);

/// <summary>As análises com bancas de todas as fases, como uma mesma versão publicada as declara.</summary>
/// <param name="Fases">As fases na ordem do edital.</param>
/// <param name="NomesDasEtapas">O nome de cada etapa, por identificador.</param>
internal sealed record AnalisesDoProcessoPorUnidade(IReadOnlyList<FaseComAnalises> Fases, IReadOnlyDictionary<Guid, string> NomesDasEtapas)
{
    /// <summary>
    /// As unidades em que se decide o acesso, cada uma uma só vez, com a primeira fase em que aparece: as que cuidam de alguma análise ou,
    /// no processo sem análise alguma, as das fases.
    /// </summary>
    internal IReadOnlyList<UnidadeDaFase> Unidades
    {
        get
        {
            UnidadeDaFase[] dasAnalises = [.. Fases.SelectMany(static fase => fase.PorUnidade.Analises).Select(static analise => analise.Unidade)];
            IEnumerable<UnidadeDaFase> queDecidem = dasAnalises.Length > 0
                ? dasAnalises
                : Fases.Select(static fase => fase.PorUnidade.DaFase).OfType<UnidadeDaFase>();
            return [.. queDecidem.DistinctBy(static unidade => unidade.UnidadeId)];
        }
    }

    /// <summary>Só as análises das unidades dadas.</summary>
    internal AnalisesDoProcessoPorUnidade SoDasUnidades(IReadOnlySet<Guid> unidades) => this with
    {
        Fases = [.. Fases.Select(fase => fase with
        {
            PorUnidade = fase.PorUnidade with
            {
                Analises = [.. fase.PorUnidade.Analises.Where(item => unidades.Contains(item.Unidade.UnidadeId))],
            },
        })],
    };

    internal static AnalisesDoProcessoPorUnidade Da(ConfiguracaoPublicada configuracao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return new(
            [.. OrdemDaConfiguracao.Fases(configuracao.Cronograma.CronogramaFases)
                .Select(fase => new FaseComAnalises(fase, AnalisesDaFasePorUnidade.Da(fase, configuracao)))],
            configuracao.Avaliacao.Etapas.ToDictionary(static etapa => etapa.Id, static etapa => etapa.Nome));
    }
}
