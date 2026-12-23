namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>O pedido de reenvio guardado no rascunho, que a pessoa candidata só vê na conclusão.</summary>
public sealed record PedidoDoRascunho(ItemDoPedido Item, string FormularioCodigo, Guid MotivoId, string? Explicacao)
{
    public override string ToString() => nameof(PedidoDoRascunho);
}

public sealed record ParecerPreliminarDoRascunho(Guid MotivoId, string? Texto)
{
    public override string ToString() => nameof(ParecerPreliminarDoRascunho);
}

/// <summary>O que uma gravação parcial traz além das marcações.</summary>
/// <param name="TrocaParecer">Falso mantém o parecer preliminar salvo; verdadeiro o troca pelo informado, ou o retira.</param>
public sealed record AlteracoesDaPreAnalise(IReadOnlyList<PedidoInformado> Pedidos, IReadOnlyList<ItemDoPedido> Retirados,
    bool TrocaParecer, ParecerPreliminarInformado? Parecer)
{
    public static AlteracoesDaPreAnalise Nenhuma { get; } = new([], [], TrocaParecer: false, Parecer: null);

    /// <summary>Uma das listas veio no pedido, mesmo vazia: só a pré-análise a envia.</summary>
    public bool ListasInformadas { get; init; }

    public bool Vazia => !ListasInformadas && Pedidos.Count == 0 && Retirados.Count == 0 && !TrocaParecer;

    public override string ToString() => nameof(AlteracoesDaPreAnalise);
}

/// <summary>O que a pré-análise sabe do cadastro ao conferir os pedidos.</summary>
/// <param name="Itens">Os documentos e dados que quem avalia lê.</param>
/// <param name="Ocultos">Os que existem no cadastro e a permissão não deixa ler: o pedido salvo sobre eles permanece.</param>
/// <param name="Motivos">Os motivos que a pré-análise oferece.</param>
public sealed record ContextoDosPedidos(
    IReadOnlyList<ItemQueAceitaPedido> Itens, IReadOnlyList<ItemDoPedido> Ocultos, IReadOnlyCollection<Guid> Motivos);

public sealed record PedidosAplicados(
    IReadOnlyList<PedidoDoRascunho> Pedidos, ParecerPreliminarDoRascunho? ParecerPreliminar, bool Mudou);
