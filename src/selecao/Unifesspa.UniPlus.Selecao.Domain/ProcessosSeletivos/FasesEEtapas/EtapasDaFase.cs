namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

/// <summary>A relação entre a fase e as etapas que acontecem nela, que só quem relaciona as duas conhece.</summary>
internal static class EtapasDaFase
{
    /// <summary>A primeira fase cujo código é o da fase da etapa.</summary>
    internal static FaseCronograma? FaseDaEtapa(this IEnumerable<FaseCronograma> fases, EtapaProcesso etapa) =>
        fases.FirstOrDefault(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal));

    /// <summary>
    /// A fase que declara o item ou, sendo o item de uma etapa, a fase dessa etapa; nula quando nenhuma fase nem etapa declara o
    /// item, ou quando a etapa dele não tem fase no cronograma.
    /// </summary>
    internal static FaseCronograma? FaseDoItem(this IReadOnlyCollection<FaseCronograma> fases, IEnumerable<EtapaProcesso> etapas, Guid produtoId) =>
        fases.FirstOrDefault(fase => fase.Produtos.Any(produto => produto.Id == produtoId))
        ?? (etapas.FirstOrDefault(etapa => etapa.Produtos.Any(produto => produto.Id == produtoId)) is { } etapaDoItem
            ? fases.FaseDaEtapa(etapaDoItem)
            : null);

    /// <summary>As etapas que acontecem na fase: as que declaram o código dela.</summary>
    internal static IEnumerable<EtapaDeclarada> DaFase(this EtapasDoProcesso etapas, FaseDeclarada fase)
    {
        ArgumentNullException.ThrowIfNull(etapas);
        ArgumentNullException.ThrowIfNull(fase);

        return etapas.Etapas.Where(etapa => etapa.AconteceNa(fase));
    }

    /// <summary>Se a etapa declara o código da fase.</summary>
    internal static bool AconteceNa(this EtapaDeclarada etapa, FaseDeclarada fase)
    {
        ArgumentNullException.ThrowIfNull(etapa);
        ArgumentNullException.ThrowIfNull(fase);

        return string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal);
    }
}
