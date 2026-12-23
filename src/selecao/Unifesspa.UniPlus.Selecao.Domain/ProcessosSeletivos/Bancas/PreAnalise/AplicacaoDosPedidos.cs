namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Aplica ao rascunho os pedidos e o parecer preliminar de uma gravação parcial.</summary>
/// <remarks>
/// Repetir o que está salvo não muda nada, e retirar é sempre aceito. Com o prazo do formulário encerrado, só se recusa o pedido novo
/// ou alterado. O pedido sobre item que deixou de fazer parte do cadastro sai do rascunho.
/// </remarks>
public static class AplicacaoDosPedidos
{
    private const string Retirados = "pedidosRetirados";

    public static Result<PedidosAplicados> Aplicar(
        ConteudoDoRascunho salvo, AlteracoesDaPreAnalise alteracoes, ContextoDosPedidos contexto)
    {
        ArgumentNullException.ThrowIfNull(salvo);
        ArgumentNullException.ThrowIfNull(alteracoes);
        ArgumentNullException.ThrowIfNull(contexto);
        IReadOnlyList<FieldError> recusas = Recusas(salvo, alteracoes, contexto);
        if (recusas.Count > 0)
        {
            return Result<PedidosAplicados>.ValidationFailure(recusas);
        }

        PedidosAplicados aplicados = Aplicados(salvo, alteracoes, contexto);
        return aplicados.Pedidos.Count > ConferenciaDosPedidos.MaximoDePedidos
            ? Result<PedidosAplicados>.ValidationFailure(
                [new FieldError("pedidos", PedidoDeReenvioErrors.QuantidadeAcimaDoLimite(ConferenciaDosPedidos.MaximoDePedidos))])
            : Result<PedidosAplicados>.Success(aplicados);
    }

    private static IReadOnlyList<FieldError> Recusas(
        ConteudoDoRascunho salvo, AlteracoesDaPreAnalise alteracoes, ContextoDosPedidos contexto) =>
    [
        .. ConferenciaDosPedidos.Conferir(alteracoes.Pedidos, contexto.Itens, contexto.Motivos),
        .. DosVencidos(salvo, alteracoes.Pedidos, contexto.Itens),
        .. DasRetiradas(alteracoes),
        .. alteracoes.TrocaParecer ? ConferenciaDosPedidos.ConferirParecer(alteracoes.Parecer, contexto.Motivos) : [],
    ];

    private static IEnumerable<FieldError> DosVencidos(
        ConteudoDoRascunho salvo, IReadOnlyList<PedidoInformado> pedidos, IReadOnlyList<ItemQueAceitaPedido> itens) =>
        pedidos.Select((pedido, posicao) => (pedido, posicao))
            .Where(par => itens.Any(item => item.Item == par.pedido.Item && item.PrazoEncerrado) && Difere(salvo, par.pedido))
            .Select(static par => new FieldError($"pedidos[{par.posicao}]", PreAnaliseErrors.PrazoEncerrado()));

    private static IReadOnlyList<FieldError> DasRetiradas(AlteracoesDaPreAnalise alteracoes)
    {
        if (alteracoes.Retirados.Count > ConferenciaDosPedidos.MaximoDePedidos)
        {
            return [new FieldError(Retirados, PedidoDeReenvioErrors.QuantidadeAcimaDoLimite(ConferenciaDosPedidos.MaximoDePedidos))];
        }

        HashSet<ItemDoPedido> vistos = [.. alteracoes.Pedidos.Select(static pedido => pedido.Item)];
        return [.. alteracoes.Retirados.SelectMany((item, posicao) => vistos.Add(item)
            ? Array.Empty<FieldError>()
            : [new FieldError($"{Retirados}[{posicao}]", PedidoDeReenvioErrors.ItemRepetido())])];
    }

    private static PedidosAplicados Aplicados(
        ConteudoDoRascunho salvo, AlteracoesDaPreAnalise alteracoes, ContextoDosPedidos contexto)
    {
        HashSet<ItemDoPedido> doCadastro = [.. contexto.Itens.Select(static item => item.Item), .. contexto.Ocultos];
        PedidoInformado[] diferentes = [.. alteracoes.Pedidos.Where(pedido => Difere(salvo, pedido))];
        HashSet<ItemDoPedido> quemSai = [.. alteracoes.Retirados, .. diferentes.Select(static pedido => pedido.Item)];
        PedidoDoRascunho[] mantidos =
            [.. salvo.Pedidos.Where(pedido => doCadastro.Contains(pedido.Item) && !quemSai.Contains(pedido.Item))];
        ParecerPreliminarDoRascunho? parecer = alteracoes.TrocaParecer ? alteracoes.Parecer?.Guardado() : salvo.ParecerPreliminar;

        // Sair sem ser trocado também é mudança: a retirada pedida e o item que deixou de fazer parte do cadastro.
        bool mudou = diferentes.Length > 0 || mantidos.Length != salvo.Pedidos.Count || parecer != salvo.ParecerPreliminar;
        return new([.. mantidos, .. diferentes.Select(pedido => pedido.Guardado(
            contexto.Itens.First(item => item.Item == pedido.Item).FormularioCodigo))], parecer, mudou);
    }

    private static bool Difere(ConteudoDoRascunho salvo, PedidoInformado pedido) =>
        salvo.Pedidos.FirstOrDefault(guardado => guardado.Item == pedido.Item) is not { } atual
        || atual.MotivoId != pedido.MotivoId
        || !string.Equals(atual.Explicacao, pedido.ExplicacaoGuardada, StringComparison.Ordinal);
}
