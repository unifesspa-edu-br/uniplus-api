namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;

using Domain.Entities;
using Domain.Interfaces;

using Services;

using Unifesspa.UniPlus.Kernel.Results;

public static class ListarAnexosDoEditalQueryHandler
{
    public static async Task<Result<AnexosDoEditalResult>> Handle(ListarAnexosDoEditalQuery query,
        IUnidadeDonaDoProcesso donos, IDocumentoAPublicarRepository documentos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(donos);
        ArgumentNullException.ThrowIfNull(documentos);
        if (await donos.DoProcessoAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false) is null)
            return Result<AnexosDoEditalResult>.Failure(AcessoAoProcesso.NaoEncontrado());
        IReadOnlyList<DocumentoAPublicar> anexos = await documentos.ListarAnexosNaoPublicadosAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return Result<AnexosDoEditalResult>.Success(AnexosDoEditalResult.DosDocumentos(anexos));
    }
}
