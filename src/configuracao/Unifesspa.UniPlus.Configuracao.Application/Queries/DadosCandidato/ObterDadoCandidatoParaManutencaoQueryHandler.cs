namespace Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Leituras;

public static class ObterDadoCandidatoParaManutencaoQueryHandler
{
    public static async Task<Result<DadoDeManutencaoDto>> Handle(
        ObterDadoCandidatoParaManutencaoQuery query,
        IDadoCandidatoRepository repository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(repository);
        DadoCandidato? dado = await repository.ObterPorIdParaLeituraAsync(query.Id, cancellationToken).ConfigureAwait(false);
        if (dado is null)
        {
            return Result<DadoDeManutencaoDto>.Failure(new DomainError(DadoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado."));
        }

        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo
            .LerAsync(repository, dado.DadosCitadosNasRegrasPadrao(), cancellationToken).ConfigureAwait(false);
        return Result<DadoDeManutencaoDto>.Success(dado.ToDto(quantidades));
    }
}
