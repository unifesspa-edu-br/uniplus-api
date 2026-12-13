namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>
/// As cópias do cadastro vivo que as fases e as bancas refazem ao congelar: a unidade responsável de cada fase e a origem de cada
/// modalidade da convocação que as bancas das fases e das etapas atendem.
/// </summary>
internal static class CopiasVivasDoCronograma
{
    internal static void Aplicar(IReadOnlyList<FaseCronograma> fases, IReadOnlyCollection<EtapaProcesso> etapas, CopiasDoCongelamento copias)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(copias);

        RegrasDoCronograma.AplicarUnidadesVivas(fases, copias.UnidadesVivas);
        foreach (BancaRequerida banca in fases.SelectMany(static fase => fase.BancasRequeridas))
        {
            banca.RecopiarModalidades(copias.ModalidadesVivas);
        }

        foreach (BancaDaEtapa banca in etapas.SelectMany(static etapa => etapa.Bancas))
        {
            banca.RecopiarModalidades(copias.ModalidadesVivas);
        }
    }
}
