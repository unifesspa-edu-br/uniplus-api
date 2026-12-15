namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica a ocorrência de uma publicação pelo item, chamada e banca.</summary>
public sealed record OcorrenciaDaPublicacao(string ItemDoEdital, Guid? ChamadaId, Guid? BancaId)
{
    public static OcorrenciaDaPublicacao DoItem(string itemDoEdital)
    {
        ArgumentNullException.ThrowIfNull(itemDoEdital);

        return new(itemDoEdital, null, null);
    }
}
