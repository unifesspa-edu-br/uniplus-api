namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>Põe cada pedido de reenvio entregue no documento ou dado a que se refere.</summary>
internal static class PedidosNaLeituraDaBanca
{
    /// <summary>Só os pedidos de item que o leitor pode ver: a explicação fala do conteúdo dele, e nem se decifra a dos outros.</summary>
    internal static EntregaDaPreAnalise QueOLeitorPodeVer(
        EntregaDaPreAnalise entrega, ConteudoDoCadastro conteudo, IReadOnlyList<SecaoDeclaradaDto> dados)
    {
        HashSet<ItemDoPedido> permitidos = [.. conteudo.Documentos.Lido.Documentos.Where(static documento => documento.AcessoPermitido)
            .Select(static documento => new ItemDoPedido(documento.Exigencia.Id, null, documento.OcorrenciaId))];
        foreach (SecaoDeclaradaDto secao in dados)
        {
            permitidos.UnionWith(secao.Itens.Where(static dado => !dado.SemAcesso).Select(static dado => new ItemDoPedido(null, dado.DadoCodigo, null)));
            permitidos.UnionWith(secao.Grupos.SelectMany(static grupo => grupo.Ocorrencias).SelectMany(ocorrencia =>
                ocorrencia.Itens.Where(static dado => !dado.SemAcesso).Select(dado => new ItemDoPedido(null, dado.DadoCodigo, ocorrencia.Id))));
        }

        IEnumerable<PedidoEntregue> pedidos = entrega.Pedidos.Select(pedido =>
            pedido with { Itens = [.. pedido.Itens.Where(item => permitidos.Contains(item.Item))] });
        return entrega with { Pedidos = [.. pedidos.Where(static pedido => pedido.Itens.Count > 0)] };
    }

    internal static IReadOnlyList<ItemDoCadastroDto> NosDocumentos(
        ConteudoDoCadastro conteudo, ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem)
    {
        return [.. conteudo.Documentos.Itens.Select(item =>
        {
            ItemDoPedido chave = new(item.Exigencia.Id, null, item.Pessoa?.OcorrenciaId);
            return porItem.Contains(chave) ? item with { PedidosDeReenvio = [.. porItem[chave]] } : item;
        })];
    }

    internal static IReadOnlyList<SecaoDeclaradaDto> NosDados(
        IReadOnlyList<SecaoDeclaradaDto> secoes, ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem) =>
    [
        .. secoes.Select(secao => secao with
        {
            Itens = [.. secao.Itens.Select(dado => ComPedidos(dado, null, porItem))],
            Grupos = [.. secao.Grupos.Select(grupo => grupo with
            {
                Ocorrencias = [.. grupo.Ocorrencias.Select(ocorrencia => ocorrencia with
                {
                    Itens = [.. ocorrencia.Itens.Select(dado => ComPedidos(dado, ocorrencia.Id, porItem))],
                })],
            })],
        }),
    ];

    private static DadoAnalisadoDto ComPedidos(
        DadoAnalisadoDto dado, string? ocorrenciaId, ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem)
    {
        ItemDoPedido chave = new(null, dado.DadoCodigo, ocorrenciaId);
        return porItem.Contains(chave) ? dado with { PedidosDeReenvio = [.. porItem[chave]] } : dado;
    }
}
