namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A decisão de um parecer sobre um documento do cadastro. Não se altera nem se exclui.</summary>
public sealed class ItemDoParecer : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid ParecerId { get; private init; }

    /// <summary>O comprovante do envio analisado: diz sobre quais arquivos a decisão foi tomada.</summary>
    public Guid ComprovanteId { get; private init; }

    public Guid ExigenciaId { get; private init; }

    /// <summary>A referência da pessoa da família no formulário; nula quando a exigência é da própria pessoa candidata.</summary>
    public string? OcorrenciaId { get; private init; }

    /// <summary>O <see cref="ConteudoDoItemDoParecer"/> cifrado.</summary>
    public ConteudoCifradoDoParecer Conteudo { get; private init; } = null!;

    private ItemDoParecer() { }

    public static ItemDoParecer Do(Guid parecerId, ItemDaAnalise item, ItemCifradoDoParecer cifrado)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentOutOfRangeException.ThrowIfEqual(parecerId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.Id, Guid.Empty, nameof(cifrado));
        ArgumentOutOfRangeException.ThrowIfEqual(cifrado.ComprovanteId, Guid.Empty, nameof(cifrado));
        return new()
        {
            Id = cifrado.Id,
            ParecerId = parecerId,
            ComprovanteId = cifrado.ComprovanteId,
            ExigenciaId = item.ExigenciaId,
            OcorrenciaId = item.OcorrenciaId,
            Conteudo = cifrado.Conteudo,
        };
    }
}
