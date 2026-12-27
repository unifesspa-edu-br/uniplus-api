namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um arquivo de uma versão do recurso que reenvia documento não aceito, com a banca que o reexamina. Não se altera nem se exclui:
/// a versão seguinte grava os seus.
/// </summary>
public sealed class DocumentoReenviadoNoRecurso : IForensicEntity
{
    public Guid Id { get; private init; }

    public Guid VersaoDoRecursoId { get; private init; }

    public Guid ArquivoId { get; private init; }

    /// <summary>O item do parecer publicado que não aceitou o documento.</summary>
    public Guid ItemDoParecerId { get; private init; }

    public Guid BancaId { get; private init; }

    public Guid ExigenciaId { get; private init; }

    /// <summary>A pessoa da família; nula no documento da própria pessoa candidata sem grupo.</summary>
    public string? OcorrenciaId { get; private init; }

    private DocumentoReenviadoNoRecurso() { }

    /// <summary>Se o arquivo reenvia este documento: a mesma exigência da mesma pessoa.</summary>
    public bool EDoDocumento(Guid exigenciaId, string? ocorrenciaId) => ExigenciaId == exigenciaId && OcorrenciaId == ocorrenciaId;

    public static DocumentoReenviadoNoRecurso De(Guid versaoDoRecursoId, DocumentoNoRecurso documento, Guid itemDoParecerId, Guid bancaId)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ExigirOrigem(versaoDoRecursoId, itemDoParecerId, bancaId);

        return new()
        {
            Id = Guid.CreateVersion7(),
            VersaoDoRecursoId = versaoDoRecursoId,
            ArquivoId = documento.ArquivoId,
            ItemDoParecerId = itemDoParecerId,
            BancaId = bancaId,
            ExigenciaId = documento.ExigenciaId,
            OcorrenciaId = documento.OcorrenciaId,
        };
    }

    private static void ExigirOrigem(Guid versaoDoRecursoId, Guid itemDoParecerId, Guid bancaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(versaoDoRecursoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(itemDoParecerId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
    }
}
