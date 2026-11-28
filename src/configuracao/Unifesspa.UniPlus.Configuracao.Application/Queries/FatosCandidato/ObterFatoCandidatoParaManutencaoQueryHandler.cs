namespace Unifesspa.UniPlus.Configuracao.Application.Queries.FatosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Leituras;

public static class ObterFatoCandidatoParaManutencaoQueryHandler
{
    public static async Task<Result<FatoDeManutencaoDto>> Handle(
        ObterFatoCandidatoParaManutencaoQuery query,
        IFatoCandidatoRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        FatoCandidato? fato = await repository.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (fato is null)
        {
            return Result<FatoDeManutencaoDto>.Failure(new DomainError(FatoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado."));
        }

        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(repository, fato.DadosCitadosNasRegrasPadrao(), cancellationToken).ConfigureAwait(false);
        return Result<FatoDeManutencaoDto>.Success(fato.ToDto(quantidades));
    }
}
