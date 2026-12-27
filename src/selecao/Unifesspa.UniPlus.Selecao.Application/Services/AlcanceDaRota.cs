namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O que uma rota alcança dos documentos a publicar de um processo, decidido por <see cref="AlcanceDosDocumentosAPublicar"/>.
/// O documento fora do alcance recebe a mesma recusa do documento inexistente. O que o sistema gera fica fora de toda rota, porque
/// tem permissão e operações próprias.
/// </summary>
/// <param name="processoId">O processo da rota.</param>
/// <param name="processoExiste">Se há processo ou rascunho com o identificador.</param>
/// <param name="fases">As fases cujos documentos a rota alcança; o valor nulo é o documento que não é de fase.</param>
internal sealed class AlcanceDaRota(Guid processoId, bool processoExiste, IReadOnlySet<Guid?> fases)
{
    public bool ProcessoExiste { get; } = processoExiste;

    public bool Alcanca(DocumentoAPublicar documento) =>
        documento.ProcessoSeletivoId == processoId && FinalidadesDeDocumento.AceitaNasRotasDeDocumentosAPublicar(documento.Finalidade) && fases.Contains(documento.FaseId);

    /// <summary>O documento que a rota pode abrir, confirmar ou remover.</summary>
    public Result<DocumentoAPublicar> Conferir(DocumentoAPublicar? documento) =>
        documento is not null && Alcanca(documento)
            ? Result<DocumentoAPublicar>.Success(documento)
            : Result<DocumentoAPublicar>.Failure(new DomainError(DocumentoAPublicarErrorCodes.NaoEncontrado, MensagensDoDocumentoAPublicar.NaoEncontrado));
}
