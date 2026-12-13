namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Vínculo de uma banca com uma publicação prevista da etapa.</summary>
public sealed class BancaDaPublicacaoDaEtapa
{
    public Guid PublicacaoPrevistaId { get; private init; }

    public Guid BancaId { get; private init; }

    private BancaDaPublicacaoDaEtapa() { }

    public static BancaDaPublicacaoDaEtapa Criar(Guid publicacaoPrevistaId, Guid bancaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(publicacaoPrevistaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        return new BancaDaPublicacaoDaEtapa { PublicacaoPrevistaId = publicacaoPrevistaId, BancaId = bancaId };
    }
}
