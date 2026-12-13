namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Vínculo de uma banca com uma publicação prevista da fase.</summary>
public sealed class BancaDaPublicacaoDaFase
{
    public Guid PublicacaoPrevistaId { get; private init; }

    public Guid BancaId { get; private init; }

    private BancaDaPublicacaoDaFase() { }

    public static BancaDaPublicacaoDaFase Criar(Guid publicacaoPrevistaId, Guid bancaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(publicacaoPrevistaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        return new BancaDaPublicacaoDaFase { PublicacaoPrevistaId = publicacaoPrevistaId, BancaId = bancaId };
    }
}
