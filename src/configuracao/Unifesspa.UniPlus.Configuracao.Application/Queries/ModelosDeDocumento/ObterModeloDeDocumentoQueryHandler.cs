namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterModeloDeDocumentoQueryHandler
{
    public static async Task<Result<ModeloDeDocumentoDoCadastroDto>> Handle(ObterModeloDeDocumentoQuery query,
        IModeloDeDocumentoRepository repository, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        ModeloDeDocumento? modelo = await repository.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result<ModeloDeDocumentoDoCadastroDto>.Failure(new DomainError(
            ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado, "O modelo de documento informado não existe."));
        IReadOnlyDictionary<Guid, TipoDocumento> tipos = await repository.ObterTiposAsync([modelo.TipoDeDocumentoId], cancellationToken).ConfigureAwait(false);
        return Result<ModeloDeDocumentoDoCadastroDto>.Success(modelo.ToDto(tipos[modelo.TipoDeDocumentoId]));
    }
}
