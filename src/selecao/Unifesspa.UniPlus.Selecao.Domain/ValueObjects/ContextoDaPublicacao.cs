namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Identifica a chamada, a configuração que a rege e a banca que publica, quando houver.</summary>
public sealed record ContextoDaPublicacao
{
    public ContextoDaPublicacao(Guid chamadaId, Guid versaoDaConfiguracaoId, Guid? bancaId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(chamadaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoDaConfiguracaoId, Guid.Empty);
        if (bancaId == Guid.Empty)
        {
            throw new ArgumentException("A banca deve ter um identificador válido.", nameof(bancaId));
        }

        ChamadaId = chamadaId;
        VersaoDaConfiguracaoId = versaoDaConfiguracaoId;
        BancaId = bancaId;
    }

    public Guid ChamadaId { get; }
    public Guid VersaoDaConfiguracaoId { get; }
    public Guid? BancaId { get; }
}
