namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica a ocorrência em que se apoiam a decisão da banca e a lista fechada.</summary>
public sealed record OcorrenciaDaHomologacao
{
    private OcorrenciaDaHomologacao(Guid processoSeletivoId, string itemDoEdital, int cicloDoItem) =>
        (ProcessoSeletivoId, ItemDoEdital, CicloDoItem) = (processoSeletivoId, itemDoEdital, cicloDoItem);

    public Guid ProcessoSeletivoId { get; }
    public string ItemDoEdital { get; }
    public int CicloDoItem { get; }

    public static OcorrenciaDaHomologacao Criar(Guid processoSeletivoId, string itemDoEdital, int cicloDoItem)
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
