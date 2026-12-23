namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a conclusão grava, com o conteúdo já cifrado.</summary>
public sealed record ConclusaoCifrada(Guid Id, ConteudoCifradoDasMarcacoes Marcacoes, ConteudoCifradoDoParecer? ParecerPreliminar,
    IReadOnlyList<PedidoCifrado> Pedidos, IReadOnlyList<DocumentoCifradoDaPreAnalise> Documentos);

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

/// <summary>Um documento que quem avalia podia abrir, antes da cifra.</summary>
public sealed record DocumentoLidoNaPreAnalise(
    Guid Id, Guid ExigenciaId, string? OcorrenciaId, Guid ComprovanteId, ArquivosAnalisados Arquivos);

/// <summary>O mesmo documento, com a quantidade e o SHA-256 do conjunto de arquivos cifrados.</summary>
public sealed record DocumentoCifradoDaPreAnalise(
    Guid Id, Guid ExigenciaId, string? OcorrenciaId, Guid ComprovanteId, ConteudoCifradoDoParecer Conteudo);
