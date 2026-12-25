namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A cópia de um item da lista escolhida, na posição em que o cadastro o listava. Não se altera nem se exclui.</summary>
public sealed class ItemDaEscolhaDaListaDeConferencia
{
    private ItemDaEscolhaDaListaDeConferencia() { }

    public Guid EscolhaId { get; private init; }

    /// <summary>Posição do item na lista, a partir de 1.</summary>
    public int Posicao { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public string Texto { get; private init; } = null!;

    internal static ItemDaEscolhaDaListaDeConferencia Copiar(Guid escolhaId, int posicao, ItemDaListaCopiado item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrEmpty(item.Chave.Valor, nameof(item));
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Texto, nameof(item));
        return new() { EscolhaId = escolhaId, Posicao = posicao, Chave = item.Chave, Texto = item.Texto };
    }

    internal ItemDaListaCopiado ComoCopiado() => new(Chave, Texto);
}
