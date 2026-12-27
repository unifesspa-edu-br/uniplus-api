namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Interfaces;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Prepara o item do edital sem escrever e junta todas as recusas que não dependem umas das outras: a forma do pedido,
/// o item, os recursos, o cálculo da classificação, o documento do resultado, os documentos enviados, a política de divulgação e o ato
/// corrigido. Nenhuma consulta lê um valor já recusado, e nenhuma corre quando o processo ou o instante foi recusado.
/// </summary>
public sealed class PreparacaoDaPublicacaoDoProdutoDoEdital(
    ConferenciaDoPedidoDoAto pedidos,
    ConferenciaDoProdutoDoEdital produtos,
    ConferenciaDoCalculoNaPublicacao calculos,
    ConferenciaDosRecursosAntesDoDefinitivo recursos,
    IPublicacoesDoCalculoRepository publicacoesDoCalculo,
    ConferenciaDaListaDoResultado listas,
    JulgamentosDosRecursosDosPreliminares julgamentos)
{
    /// <param name="command">O pedido.</param>
    /// <param name="faseDoItem">A fase em que o acesso foi decidido, com o processo bloqueado.</param>
    /// <param name="cancellationToken">Cancela a preparação.</param>
    internal async Task<Result<AtoAPublicar>> PrepararAsync(
        PublicarProdutoDoEditalCommand command, Guid faseDoItem, CancellationToken cancellationToken)
    {
        PedidoDoAtoConferido pedido = await pedidos
            .ConferirAsync(command, ConferenciaDaListaDoResultado.RecusasDaForma(command), faseDoItem, cancellationToken).ConfigureAwait(false);
        ProdutoDoEditalConferido produto = await ProdutoAsync(command, pedido, cancellationToken).ConfigureAwait(false);
        CalculoNaPublicacaoConferido calculo = await calculos
            .ConferirAsync(pedido, produto, command.InformaODocumentoDoResultado, cancellationToken).ConfigureAwait(false);
        PublicacaoDoCalculo? doAtoCorrigido = await CalculoDoAtoCorrigidoAsync(pedido.Pedido.Correcao, produto, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> dosRecursos = await recursos.RecusasAsync(pedido, produto, cancellationToken).ConfigureAwait(false);
        ListaDoResultadoConferida lista = await listas.ConferirAsync(command, pedido, calculo, cancellationToken).ConfigureAwait(false);

        Result<AtoAPublicar> reunido = pedido.Reunir(
            [.. produto.DoItem, .. dosRecursos, .. calculo.Recusas, .. lista.Recusas],
            [.. produto.DaPolitica, .. produto.DaCorrecao],
            () => lista.Em(Ato(pedido, produto) with { Calculo = calculo.Calculo, CalculoDoAtoCorrigido = doAtoCorrigido }));
        return await ComJulgamentosAsync(reunido, produto, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoAPublicar>> ComJulgamentosAsync(
        Result<AtoAPublicar> reunido, ProdutoDoEditalConferido produto, CancellationToken cancellationToken)
    {
        if (reunido.IsFailure || reunido.Value is not { } ato) return reunido;

        IReadOnlyList<JulgamentoComposto> compostos = await julgamentos.ListarAsync(ato, produto.Declarado, cancellationToken).ConfigureAwait(false);
        return Result<AtoAPublicar>.Success(ato with { JulgamentosCompostos = compostos });
    }

    private static AtoAPublicar Ato(PedidoDoAtoConferido pedido, ProdutoDoEditalConferido produto) =>
        pedido.Ato(produto.Tipo!, produto.Item, produto.ContaId) with { Prazo = produto.Prazo, Orgao = produto.Orgao! };

    private async Task<ProdutoDoEditalConferido> ProdutoAsync(
        PublicarProdutoDoEditalCommand command, PedidoDoAtoConferido pedido, CancellationToken cancellationToken) =>
        pedido.Estado is { } estado
            ? await produtos.ConferirAsync(command, pedido.Pedido.Correcao, estado.Instante, cancellationToken).ConfigureAwait(false)
            : ProdutoDoEditalConferido.NaoConsultado;

    private async Task<PublicacaoDoCalculo?> CalculoDoAtoCorrigidoAsync(CorrecaoPedida correcao, ProdutoDoEditalConferido produto, CancellationToken cancellationToken) =>
        correcao.AtoCorrigidoId is { } corrigido && produto is { Item: not null, DaCorrecao.Count: 0 }
            ? await publicacoesDoCalculo.ObterDoAtoAsync(corrigido, cancellationToken).ConfigureAwait(false)
            : null;
}
