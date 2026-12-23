namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>
/// Confere os pedidos de reenvio e o parecer preliminar de quem avalia na pré-análise: cada um leva um motivo, e o texto é opcional
/// (UNI-REQ-0642).
/// </summary>
/// <remarks>
/// O prazo não se confere aqui: quem grava o rascunho recusa o pedido vencido, e quem conclui o deixa de fora sem ficar preso.
/// </remarks>
public static class ConferenciaDosPedidos
{
    public const int MaximoDePedidos = 100;

    private const string Lista = "pedidos";
    private const string Parecer = "parecerPreliminar";

    /// <param name="pedidos">Na ordem em que vieram: a recusa aponta a posição.</param>
    /// <param name="itens">Os documentos e dados do cadastro que quem avalia lê.</param>
    /// <param name="motivos">Os motivos que a pré-análise oferece.</param>
    public static IReadOnlyList<FieldError> Conferir(IReadOnlyList<PedidoInformado> pedidos, IReadOnlyList<ItemQueAceitaPedido> itens,
        IReadOnlyCollection<Guid> motivos)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        ArgumentNullException.ThrowIfNull(itens);
        ArgumentNullException.ThrowIfNull(motivos);
        if (pedidos.Count > MaximoDePedidos)
        {
            return [new FieldError(Lista, PedidoDeReenvioErrors.QuantidadeAcimaDoLimite(MaximoDePedidos))];
        }

        HashSet<ItemDoPedido> vistos = [];
        return [.. pedidos.SelectMany((pedido, posicao) => DoPedido(pedido, $"{Lista}[{posicao}]", vistos, itens, motivos))];
    }

    public static IReadOnlyList<FieldError> ConferirParecer(ParecerPreliminarInformado? parecer, IReadOnlyCollection<Guid> motivos)
    {
        ArgumentNullException.ThrowIfNull(motivos);
        return parecer is null
            ? []
            :
            [
                .. DoMotivo(parecer.MotivoId, motivos).Select(static recusa => new FieldError($"{Parecer}.motivoId", recusa)),
                .. TextoDoParecer.DaExplicacao(parecer.Texto).Recusas.Select(static recusa => new FieldError($"{Parecer}.texto", recusa)),
            ];
    }

    private static IEnumerable<FieldError> DoPedido(PedidoInformado pedido, string campo, HashSet<ItemDoPedido> vistos,
        IReadOnlyList<ItemQueAceitaPedido> itens, IReadOnlyCollection<Guid> motivos) =>
    [
        .. DoItem(pedido.Item, vistos, itens).Select(recusa => new FieldError(campo, recusa)),
        .. DoMotivo(pedido.MotivoId, motivos).Select(recusa => new FieldError($"{campo}.motivoId", recusa)),
        .. TextoDoParecer.DaExplicacaoDoPedido(pedido.Explicacao).Recusas.Select(recusa => new FieldError($"{campo}.explicacao", recusa)),
    ];

    private static IReadOnlyList<DomainError> DoItem(ItemDoPedido item, HashSet<ItemDoPedido> vistos, IReadOnlyList<ItemQueAceitaPedido> itens)
    {
        ItemQueAceitaPedido? conhecido = itens.FirstOrDefault(candidato => candidato.Item == item);
        if (conhecido is null)
        {
            return [PedidoDeReenvioErrors.ItemDesconhecido()];
        }

        return vistos.Add(item) ? DaSituacao(conhecido) : [PedidoDeReenvioErrors.ItemRepetido()];
    }

    private static IReadOnlyList<DomainError> DaSituacao(ItemQueAceitaPedido item) =>
        item.AguardandoCorrecao ? [PedidoDeReenvioErrors.JaRegistrado()] : [];

    private static IReadOnlyList<DomainError> DoMotivo(Guid? motivoId, IReadOnlyCollection<Guid> motivos)
    {
        if (motivoId is not { } informado)
        {
            return [PreAnaliseErrors.MotivoNaoInformado()];
        }

        return motivos.Contains(informado) ? [] : [PreAnaliseErrors.MotivoNaoSeAplica()];
    }
}
