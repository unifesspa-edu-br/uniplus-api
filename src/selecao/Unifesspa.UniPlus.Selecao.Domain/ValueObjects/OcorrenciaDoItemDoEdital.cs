namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um item do edital de um processo, num dos ciclos de divulgação dele.</summary>
public sealed record OcorrenciaDoItemDoEdital
{
    private OcorrenciaDoItemDoEdital(Guid processoSeletivoId, string itemDoEdital, int cicloDoItem) =>
        (ProcessoSeletivoId, ItemDoEdital, CicloDoItem) = (processoSeletivoId, itemDoEdital, cicloDoItem);

    public Guid ProcessoSeletivoId { get; }
    public string ItemDoEdital { get; }
    public int CicloDoItem { get; }

    public static OcorrenciaDoItemDoEdital Criar(Guid processoSeletivoId, string itemDoEdital, int cicloDoItem)
    {
        if (processoSeletivoId == Guid.Empty)
        {
            throw new ArgumentException("O processo seletivo deve ser informado.", nameof(processoSeletivoId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(itemDoEdital);
        ArgumentOutOfRangeException.ThrowIfLessThan(cicloDoItem, 1);
        return new(processoSeletivoId, itemDoEdital, cicloDoItem);
    }
}
