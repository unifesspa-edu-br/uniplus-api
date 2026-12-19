namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Eliminacao;

using Interfaces;

using Services;

/// <summary>
/// Uma etapa ausente da lista significa que nada foi lançado para ela.
/// </summary>
public sealed record AvaliacaoParaEliminacao
{
    public AvaliacaoParaEliminacao(
        IReadOnlyList<AreaDaAvaliacao> areas,
        EvidenciaDoRetornoDoInep? retornoDoInep,
        IReadOnlyList<ResultadoNaEtapa> etapas)
    {
        ArgumentNullException.ThrowIfNull(areas);
        ArgumentNullException.ThrowIfNull(etapas);
        Areas = areas;
        RetornoDoInep = retornoDoInep;
        Etapas = etapas;
    }

    public IReadOnlyList<AreaDaAvaliacao> Areas { get; }
    public EvidenciaDoRetornoDoInep? RetornoDoInep { get; }
    public IReadOnlyList<ResultadoNaEtapa> Etapas { get; }
}
