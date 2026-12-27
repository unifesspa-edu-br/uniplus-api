namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Um documento que o parecer publicado não aceitou e que a pessoa anexa de novo no recurso: uma exigência de uma pessoa da família.
/// </summary>
/// <remarks>É dado pessoal sensível: não vai para log nem para evento.</remarks>
public sealed record DocumentoAReenviarNoRecurso
{
    /// <summary>O item do parecer que não aceitou o documento.</summary>
    public required Guid ItemDoParecerId { get; init; }

    public required Guid ExigenciaId { get; init; }

    /// <summary>A referência da pessoa da família no formulário; nula quando a exigência é da própria pessoa candidata.</summary>
    public required string? OcorrenciaId { get; init; }

    public required string NomeDoDocumento { get; init; }

    /// <summary>A decisão do parecer sobre o documento.</summary>
    public required ResultadoDoItemDoParecer Resultado { get; init; }

    /// <summary>O motivo de não aceitar, pelo identificador que o parecer guarda.</summary>
    public required Guid? MotivoId { get; init; }

    public required string? Texto { get; init; }

    /// <summary>Os itens do edital que o documento descumpre.</summary>
    public required IReadOnlyList<string> ItensDoEdital { get; init; }

    public required IReadOnlyList<FormatoPermitido> FormatosAceitos { get; init; }

    /// <summary>O menor limite entre os formatos aceitos; o envio confere o limite do formato do arquivo.</summary>
    public required long TamanhoMaximoBytes { get; init; }

    public override string ToString() => nameof(DocumentoAReenviarNoRecurso);
}
