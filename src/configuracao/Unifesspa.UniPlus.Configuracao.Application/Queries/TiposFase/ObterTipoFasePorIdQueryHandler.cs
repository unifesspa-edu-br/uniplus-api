namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TiposFase;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterTipoFasePorIdQueryHandler
{
    public static async Task<Result<TipoFaseDto>> Handle(
        ObterTipoFasePorIdQuery query,
        ITipoFaseRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);

        TipoFase? fase = await repository
            .ObterPorIdParaLeituraAsync(query.Id, cancellationToken)
            .ConfigureAwait(false);

        return fase is null
            ? Result<TipoFaseDto>.Failure(new DomainError(TipoFaseErrorCodes.NaoEncontrado, "Tipo de fase não encontrado."))
            : Result<TipoFaseDto>.Success(fase.ToDto());
    }
}
