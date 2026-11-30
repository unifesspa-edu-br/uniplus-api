namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

public static class ObterDadoCandidatoPorCodigoQueryHandler
{
    public static async Task<Result<DadoDoCatalogoDto>> Handle(
        ObterDadoCandidatoPorCodigoQuery query,
        IDadoCandidatoDoCatalogoReader reader,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(reader);

        DadoDoCatalogoDto? dado = await reader
            .ObterPorCodigoAsync(query.Codigo, cancellationToken)
            .ConfigureAwait(false);

        return dado is null
            ? Result<DadoDoCatalogoDto>.Failure(new DomainError(DadoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado."))
            : Result<DadoDoCatalogoDto>.Success(dado);
    }
}
