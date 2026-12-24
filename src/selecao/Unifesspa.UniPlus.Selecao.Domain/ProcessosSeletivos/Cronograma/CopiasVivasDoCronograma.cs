namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>
/// As cópias do cadastro vivo que as fases e as bancas refazem ao congelar: a unidade responsável de cada fase, a que cuida
/// das bancas de cada etapa e a origem de cada modalidade da convocação que as bancas das fases e das etapas atendem.
/// </summary>
internal static class CopiasVivasDoCronograma
{
    internal static void Aplicar(IReadOnlyList<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas, IReadOnlyCollection<IdentidadeDaBanca> identidades, CopiasDoCongelamento copias)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(identidades);
        ArgumentNullException.ThrowIfNull(copias);

        RegrasDoCronograma.AplicarUnidadesVivas(fases, etapas, copias.UnidadesVivas);
        foreach (IdentidadeDaBanca identidade in identidades)
        {
            identidade.RecopiarModalidades(copias.ModalidadesVivas);
        }
    }
}
