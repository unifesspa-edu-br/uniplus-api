namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

internal static class DocumentoDoProcesso
{
    public static Result<DocumentoAPublicar> Conferir(DocumentoAPublicar? documento, Guid processoId) =>
        documento is null || documento.ProcessoSeletivoId != processoId
            ? Result<DocumentoAPublicar>.Failure(new DomainError(DocumentoAPublicarErrorCodes.NaoEncontrado, MensagensDoDocumentoAPublicar.NaoEncontrado))
            : Result<DocumentoAPublicar>.Success(documento);
}
