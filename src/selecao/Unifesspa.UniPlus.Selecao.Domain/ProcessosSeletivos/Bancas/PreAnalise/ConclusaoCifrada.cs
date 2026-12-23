namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a conclusão grava, com o conteúdo já cifrado.</summary>
public sealed record ConclusaoCifrada(Guid Id, ConteudoCifradoDasMarcacoes Marcacoes, ConteudoCifradoDoParecer? ParecerPreliminar,
    IReadOnlyList<PedidoCifrado> Pedidos);

/// <summary>Os itens pedidos de um formulário e o último envio dele que foi conferido, ausente se nunca foi enviado.</summary>
public sealed record PedidoCifrado(string FormularioCodigo, Guid? ComprovanteId, IReadOnlyList<ItemCifradoDoPedido> Itens);

public sealed record ItemCifradoDoPedido(Guid Id, ItemDoPedido Item, ConteudoCifradoDoParecer Conteudo, byte[] ResumoDoConferido);

/// <summary>O motivo e a explicação de um item pedido, presos ao registro dele.</summary>
public sealed record ConteudoDoItemDoPedido(Guid ItemDoPedidoId, Guid MotivoId, string? Explicacao)
{
    public override string ToString() => nameof(ConteudoDoItemDoPedido);
}

/// <summary>O motivo e o texto do parecer preliminar, presos à conclusão que o registrou.</summary>
public sealed record ConteudoDoParecerPreliminar(Guid ConclusaoId, Guid MotivoId, string? Texto)
{
    public override string ToString() => nameof(ConteudoDoParecerPreliminar);
}
