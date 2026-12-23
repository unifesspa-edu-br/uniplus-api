namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Prepara o item do edital sem escrever e junta todas as recusas que não dependem umas das outras: a forma do pedido,
/// o item, os documentos, a política de divulgação e o ato corrigido. Nenhuma consulta lê um valor já recusado, e nenhuma
/// corre quando o processo ou o instante foi recusado.
/// </summary>
public sealed class PreparacaoDaPublicacaoDoProdutoDoEdital(
    ConferenciaDoPedidoDoAto pedidos,
    ConferenciaDoProdutoDoEdital produtos,
    ConferenciaDosRecursosAntesDoDefinitivo recursos,
    IPublicacoesDoCalculoRepository publicacoesDoCalculo)
{
    internal async Task<Result<AtoAPublicar>> PrepararAsync(PublicarProdutoDoEditalCommand command, CancellationToken cancellationToken)
    {
        PedidoDoAtoConferido pedido = await pedidos.ConferirAsync(command, [], cancellationToken).ConfigureAwait(false);
        ProdutoDoEditalConferido produto = pedido.Estado is { } estado
            ? await produtos.ConferirAsync(command, pedido.Pedido.Correcao, estado.Instante, cancellationToken).ConfigureAwait(false)
            : ProdutoDoEditalConferido.NaoConsultado;
        PublicacaoDoCalculo? doAtoCorrigido = await CalculoDoAtoCorrigidoAsync(pedido.Pedido.Correcao, produto, cancellationToken).ConfigureAwait(false);

        return pedido.Reunir(
            [.. produto.DoItem, .. await recursos.RecusasAsync(pedido, produto, cancellationToken).ConfigureAwait(false)],
            [.. produto.DaPolitica, .. produto.DaCorrecao],
            () => pedido.Ato(produto.Tipo!, produto.Item, produto.ContaId) with
            {
                Prazo = produto.Prazo,
                Orgao = produto.Orgao!,
                CalculoDoAtoCorrigido = doAtoCorrigido,
            });
    }

    private async Task<PublicacaoDoCalculo?> CalculoDoAtoCorrigidoAsync(CorrecaoPedida correcao, ProdutoDoEditalConferido produto, CancellationToken cancellationToken) =>
        correcao.AtoCorrigidoId is { } corrigido && produto is { Item: not null, DaCorrecao.Count: 0 }
            ? await publicacoesDoCalculo.ObterDoAtoAsync(corrigido, cancellationToken).ConfigureAwait(false)
            : null;
}
