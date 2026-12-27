namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

/// <summary>Põe cada pedido de reenvio entregue no documento ou dado a que se refere.</summary>
internal static class PedidosNaLeituraDaBanca
{
    /// <summary>Só os pedidos de item que o leitor pode ver: a explicação fala do conteúdo dele, e nem se decifra a dos outros.</summary>
    internal static EntregaDaPreAnalise QueOLeitorPodeVer(
        EntregaDaPreAnalise entrega, ConteudoDoCadastro conteudo, IReadOnlyList<SecaoDeclaradaDto> dados)
    {
        HashSet<ItemDoPedido> permitidos = [.. Abriveis(conteudo).Select(Item)];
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

    /// <param name="exigencias">Todas as da versão da convocação: dizem que documentos usam o mesmo arquivo.</param>
    internal static IReadOnlyList<ItemDoCadastroDto> NosDocumentos(
        ConteudoDoCadastro conteudo, ILookup<ItemDoPedido, PedidoDeReenvioDoItemDto> porItem,
        EntregaDaPreAnalise entrega, IReadOnlyCollection<DocumentoExigido> exigencias)
    {
        HashSet<ItemDoPedido> reenviados = ComOArquivoReenviado(conteudo, entrega, exigencias);
        return [.. conteudo.Documentos.Itens.Select(item =>
        {
            ItemDoPedido chave = new(item.Exigencia.Id, null, item.Pessoa?.OcorrenciaId);
            return item with
            {
                PedidosDeReenvio = porItem.Contains(chave) ? [.. porItem[chave]] : null,
                ArquivoReenviado = reenviados.Contains(chave),
            };
        })];
    }

    // Os dois lados saem dos documentos que o leitor pode abrir: a marca não revela pedido feito em documento fechado para ele.
    private static HashSet<ItemDoPedido> ComOArquivoReenviado(
        ConteudoDoCadastro conteudo, EntregaDaPreAnalise entrega, IReadOnlyCollection<DocumentoExigido> exigencias)
    {
        HashSet<ItemDoPedido> trocados = [.. entrega.Pedidos.SelectMany(static pedido => pedido.Itens)
            .Where(static item => item.Situacao == SituacaoDoPedidoDeReenvio.AlteradoNoFormulario).Select(static item => item.Item)];
        ILookup<(Guid ExigenciaQueRecebe, string? OcorrenciaId), ItemDoPedido> porArquivo = Abriveis(conteudo).ToLookup(
            documento => (EnvioDasExigencias.QueRecebeOArquivoDe(exigencias, documento.Exigencia).Id, documento.OcorrenciaId), Item);
        return [.. porArquivo.Where(documentos => documentos.Any(trocados.Contains)).SelectMany(static documentos => documentos)];
    }

    private static IEnumerable<DocumentoDoCadastro> Abriveis(ConteudoDoCadastro conteudo) =>
        conteudo.Documentos.Lido.Documentos.Where(static documento => documento.AcessoPermitido);

    private static ItemDoPedido Item(DocumentoDoCadastro documento) => new(documento.Exigencia.Id, null, documento.OcorrenciaId);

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
