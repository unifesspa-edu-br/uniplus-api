namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>O pedido de reenvio sobre um formulário, entregue à pessoa na conclusão. Só recebe inclusão.</summary>
public sealed class PedidoDeReenvio : IForensicEntity
{
    private readonly List<ItemDoPedidoDeReenvio> _itens = [];

    public Guid Id { get; private init; }
    public Guid ConclusaoId { get; private init; }
    public string FormularioCodigo { get; private init; } = null!;

    /// <summary>O último envio do formulário que foi conferido; nulo se a pessoa nunca o enviou.</summary>
    public Guid? ComprovanteId { get; private init; }

    public IReadOnlyCollection<ItemDoPedidoDeReenvio> Itens => _itens.AsReadOnly();

    private PedidoDeReenvio() { }

    public static PedidoDeReenvio Do(Guid conclusaoId, PedidoCifrado cifrado)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentException.ThrowIfNullOrWhiteSpace(cifrado.FormularioCodigo, nameof(cifrado));
        ArgumentOutOfRangeException.ThrowIfZero(cifrado.Itens.Count, nameof(cifrado));
        PedidoDeReenvio pedido = new()
        {
            Id = Guid.CreateVersion7(),
            ConclusaoId = conclusaoId,
            FormularioCodigo = cifrado.FormularioCodigo,
            ComprovanteId = cifrado.ComprovanteId,
        };
        pedido._itens.AddRange(cifrado.Itens.Select(item => ItemDoPedidoDeReenvio.Do(pedido.Id, item)));
        return pedido;
    }
}
