namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um documento, pela exigência, ou um dado declarado, pelo código, que a pessoa é chamada a reenviar.</summary>
public sealed class ItemDoPedidoDeReenvio : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid PedidoId { get; private init; }
    public Guid? ExigenciaId { get; private init; }
    public string? DadoCodigo { get; private init; }
    public string? OcorrenciaId { get; private init; }

    /// <summary>O motivo e a explicação, cifrados.</summary>
    public ConteudoCifradoDoParecer Conteudo { get; private init; } = null!;

    /// <summary>Resumo do que a banca conferiu no item, para dizer se a pessoa o mudou depois.</summary>
    public byte[] ResumoDoConferido { get; private init; } = null!;

    private ItemDoPedidoDeReenvio() { }

    public static ItemDoPedidoDeReenvio Do(Guid pedidoId, ItemCifradoDoPedido cifrado)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.Id, Guid.Empty, nameof(cifrado));
        ArgumentNullException.ThrowIfNull(cifrado.ResumoDoConferido, nameof(cifrado));
        ConferirOItem(cifrado.Item);
        return new()
        {
            Id = cifrado.Id,
            PedidoId = pedidoId,
            ExigenciaId = cifrado.Item.ExigenciaId,
            DadoCodigo = cifrado.Item.DadoCodigo,
            OcorrenciaId = cifrado.Item.OcorrenciaId,
            Conteudo = cifrado.Conteudo,
            ResumoDoConferido = cifrado.ResumoDoConferido,
        };
    }

    private static void ConferirOItem(ItemDoPedido item)
    {
        if (item.ExigenciaId is null == (item.DadoCodigo is null))
        {
            throw new ArgumentException("O item do pedido é um documento ou um dado declarado.", nameof(item));
        }
    }
}
