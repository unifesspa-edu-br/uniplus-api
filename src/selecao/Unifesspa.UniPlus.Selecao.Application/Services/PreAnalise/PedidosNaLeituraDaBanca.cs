namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <summary>Põe cada pedido de reenvio entregue no documento ou dado a que se refere.</summary>
internal static class PedidosNaLeituraDaBanca
{
    /// <summary>O item que o leitor não pode ver não leva o pedido: a explicação fala do conteúdo dele.</summary>
    internal static IReadOnlyList<ItemDoCadastroDto> NosDocumentos(
        ConteudoDoCadastro conteudo, ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem)
    {
        HashSet<ItemDoPedido> fechados =
        [
            .. conteudo.Documentos.Lido.Documentos.Where(static documento => documento.SemAcesso)
                .Select(static documento => new ItemDoPedido(documento.Exigencia.Id, null, documento.OcorrenciaId)),
        ];
        return [.. conteudo.Documentos.Itens.Select(item =>
        {
            ItemDoPedido chave = new(item.Exigencia.Id, null, item.Pessoa?.OcorrenciaId);
            return porItem.Contains(chave) && !fechados.Contains(chave) ? item with { PedidosDeReenvio = [.. porItem[chave]] } : item;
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
        return porItem.Contains(chave) && !dado.SemAcesso ? dado with { PedidosDeReenvio = [.. porItem[chave]] } : dado;
    }
}
