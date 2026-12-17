namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Abstractions;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

/// <summary>O detalhe de um envio ao INEP, com suas partes.</summary>
public static class ObterEnvioAoInepQueryHandler
{
    public static async Task<Result<GeracaoDeEnvioDto>> Handle(
        ObterEnvioAoInepQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        IGeracaoDeEnvioAoInepRepository geracoes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(geracoes);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, exigeNotaDoEnem: false, cancellationToken)
            .ConfigureAwait(false);
        return escopo.IsFailure ? Result<GeracaoDeEnvioDto>.Failure(escopo.Error!)
            : await ConsultarAsync(query, geracoes, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<GeracaoDeEnvioDto>> ConsultarAsync(
        ObterEnvioAoInepQuery query, IGeracaoDeEnvioAoInepRepository geracoes, CancellationToken cancellationToken)
    {
        GeracaoDeEnvioAoInep? geracao = await geracoes.ObterAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.EnvioId, cancellationToken)
            .ConfigureAwait(false);
        return geracao is null
            ? Result<GeracaoDeEnvioDto>.Failure(new DomainError(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado,
                "O envio informado não pertence a esta edição do processo."))
            : Result<GeracaoDeEnvioDto>.Success(GeracaoDeEnvioDto.De(geracao));
    }
}
