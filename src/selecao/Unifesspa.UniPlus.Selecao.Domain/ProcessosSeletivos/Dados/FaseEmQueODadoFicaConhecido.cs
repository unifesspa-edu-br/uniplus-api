namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A fase em que o dado fica conhecido no processo e a recusa de citá-lo antes dela (UNI-REQ-0144, UNI-REQ-0077): o único
/// lugar que decide se o dado é resolvido em fase posterior à da exigência. O dado fica conhecido na mais tardia, pela ordem
/// do cronograma, entre a fase em que o catálogo o situa, as fases dos formulários que o coletam e as fases das dependências;
/// a fase do catálogo que o cronograma não tem é recusada, também quando é a de uma dependência.
/// </summary>
internal static class FaseEmQueODadoFicaConhecido
{
    internal static FaseConhecida Resolver(IOrigensDoDado origens, OrdemDoCronograma ordem, string dado) =>
        Resolver(origens, ordem, dado, []);

    /// <summary>A recusa de a fase em que o dado fica conhecido ser a de uma fase posterior à da exigência, ou a recusa da resolução.</summary>
    internal static DomainError? RecusaDeFasePosterior(string dado, FaseConhecida conhecida, FaseCronograma faseDaExigencia, OrdemDoCronograma ordem) =>
        conhecida.Recusa ?? (conhecida.Fase is { } fase && ordem.Posterior(fase, faseDaExigencia)
            ? new DomainError(
                ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior,
                $"O nome-chave '{dado}' identifica um dado conhecido na fase {fase.Citacao} (ordem {fase.Ordem}), posterior à fase de uso (ordem {faseDaExigencia.Ordem}). Escolha um dado conhecido até a fase de uso, mova a etapa para uma fase no momento da inscrição ou depois, ou marque a fase como no mesmo momento da anterior.")
            : null);

    private static FaseConhecida Resolver(IOrigensDoDado origens, OrdemDoCronograma ordem, string dado, HashSet<string> emAvaliacao)
    {
        FaseConhecida doCatalogo = FaseDoCatalogo(origens, dado);
        if (doCatalogo.Recusa is not null)
        {
            return doCatalogo;
        }

        FaseConhecida dasDependencias = emAvaliacao.Add(dado) ? FaseDasDependencias(origens, ordem, dado, emAvaliacao) : FaseConhecida.Nenhuma;

        return dasDependencias.Recusa is not null
            ? dasDependencias
            : new FaseConhecida(ordem.MaisTardia([doCatalogo.Fase, .. origens.FasesDosFormulariosQueColetam(dado), dasDependencias.Fase]), null);
    }

    private static FaseConhecida FaseDoCatalogo(IOrigensDoDado origens, string dado)
    {
        if (origens.CodigoDaFaseDoCatalogo(dado) is not { } codigo)
        {
            return FaseConhecida.Nenhuma;
        }

        return FaseDoPontoDeResolucao(codigo, origens.Cronograma) is { } fase
            ? new FaseConhecida(fase, null)
            : new FaseConhecida(null, new DomainError(
                ProcessoSeletivoErrorCodes.FaseDoDadoForaDoCronograma,
                $"O nome-chave '{dado}' identifica um dado conhecido na fase '{codigo}', que não está no cronograma deste processo. Inclua a fase no cronograma ou escolha outro dado."));
    }

    /// <summary>
    /// A fase do cronograma em que o catálogo situa o dado. O ponto da inscrição é a fase que ancora o período de inscrição, a de
    /// menor ordem entre as que coletam inscrição, qualquer que seja o código dela (UNI-REQ-0151); os demais pontos são a fase do
    /// mesmo código. Nula quando o cronograma não tem a fase.
    /// </summary>
    internal static FaseCronograma? FaseDoPontoDeResolucao(string codigoNoCatalogo, IEnumerable<FaseCronograma> cronograma) =>
        string.Equals(codigoNoCatalogo, PontoDeResolucaoDaInscricao.Codigo, StringComparison.Ordinal)
            ? ReferenciaTemporalDosDados.FaseQueAncoraOPeriodoDeInscricao(cronograma, static fase => fase.ColetaInscricao, static fase => fase.Ordem)
            : cronograma.FirstOrDefault(fase => string.Equals(fase.Codigo, codigoNoCatalogo, StringComparison.Ordinal));

    // As dependências seguem a ordem declarada, e a primeira recusa encerra o percurso.
    private static FaseConhecida FaseDasDependencias(IOrigensDoDado origens, OrdemDoCronograma ordem, string dado, HashSet<string> emAvaliacao)
    {
        List<FaseCronograma?> fases = [];
        foreach (string dependencia in origens.Dependencias(dado))
        {
            FaseConhecida daDependencia = Resolver(origens, ordem, dependencia, emAvaliacao);
            if (daDependencia.Recusa is not null)
            {
                return daDependencia;
            }

            fases.Add(daDependencia.Fase);
        }

        return new FaseConhecida(ordem.MaisTardia(fases), null);
    }
}

/// <summary>A fase em que o dado fica conhecido, ou a recusa da resolução; sem fase nem recusa, nenhuma fase o situa.</summary>
internal sealed record FaseConhecida(FaseCronograma? Fase, DomainError? Recusa)
{
    internal static FaseConhecida Nenhuma { get; } = new(null, null);
}
