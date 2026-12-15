namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Uma banca que publica uma publicação prevista da etapa, na posição em que o documento a lista. A chave declarada identifica a
/// linha; a identidade da banca é derivada pelo processo e fica nula quando a banca foi retirada ou nunca existiu.
/// </summary>
public sealed class BancaDaPublicacaoDaEtapa
{
    public Guid PublicacaoPrevistaId { get; private init; }

    public ChaveLocal Chave { get; private init; }

    /// <summary>Identidade da banca que a chave cita, quando ela existe no processo; nunca vem do cliente.</summary>
    public Guid? BancaId { get; private set; }

    /// <summary>Posição na lista, a partir de 1.</summary>
    public int Posicao { get; private set; }

    private BancaDaPublicacaoDaEtapa() { }

    public static BancaDaPublicacaoDaEtapa Criar(Guid publicacaoPrevistaId, ChaveLocal chave, int posicao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(publicacaoPrevistaId, Guid.Empty);
        ArgumentException.ThrowIfNullOrEmpty(chave.Valor, nameof(chave));
        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);
        return new BancaDaPublicacaoDaEtapa { PublicacaoPrevistaId = publicacaoPrevistaId, Chave = chave, Posicao = posicao };
    }

    internal void ResolverBanca(Guid? bancaId) => BancaId = bancaId;

    internal void Reposicionar(int posicao) => Posicao = posicao;
}
