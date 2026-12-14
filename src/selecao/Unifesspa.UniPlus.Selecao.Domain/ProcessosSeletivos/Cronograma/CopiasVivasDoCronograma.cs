namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>
/// As cópias do cadastro vivo que as fases e as bancas refazem ao congelar: a unidade responsável de cada fase e a origem de cada
/// modalidade da convocação que as bancas das fases e das etapas atendem.
/// </summary>
internal static class CopiasVivasDoCronograma
{
    internal static void Aplicar(IReadOnlyList<FaseCronograma> fases, IReadOnlyCollection<IdentidadeDaBanca> identidades, CopiasDoCongelamento copias)
    {
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(identidades);
        ArgumentNullException.ThrowIfNull(copias);

        RegrasDoCronograma.AplicarUnidadesVivas(fases, copias.UnidadesVivas);
        foreach (IdentidadeDaBanca identidade in identidades)
        {
            identidade.RecopiarModalidades(copias.ModalidadesVivas);
        }
    }
}
