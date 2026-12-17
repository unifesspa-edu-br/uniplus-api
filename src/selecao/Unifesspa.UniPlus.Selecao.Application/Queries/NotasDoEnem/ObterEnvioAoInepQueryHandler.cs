namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Abstractions;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.NotasDoEnem;

/// <summary>O detalhe de um envio ao INEP, com suas partes.</summary>
public static class ObterEnvioAoInepQueryHandler
{
    public static async Task<Result<GeracaoDeEnvioDto>> Handle(
        ObterEnvioAoInepQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        LeitorDoEnvioDaEdicao leitor, IRecebimentoDeParteDoEnvioRepository recebimentos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(recebimentos);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.VersaoConfiguracaoAutorizadaId,
            exigeNotaDoEnem: false, cancellationToken)
            .ConfigureAwait(false);
        return escopo.IsFailure ? Result<GeracaoDeEnvioDto>.Failure(escopo.Error!)
            : await ConsultarAsync(query, leitor, recebimentos, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<GeracaoDeEnvioDto>> ConsultarAsync(
        ObterEnvioAoInepQuery query, LeitorDoEnvioDaEdicao leitor, IRecebimentoDeParteDoEnvioRepository recebimentos, CancellationToken cancellationToken)
    {
        Result<GeracaoDeEnvioAoInep> geracao = await leitor.ObterEnvioAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.EnvioId, cancellationToken).ConfigureAwait(false);
        if (geracao.IsFailure) return Result<GeracaoDeEnvioDto>.ValidationFailure(geracao.Errors);
        IReadOnlyList<RecebimentoDeParteDoEnvio> registros = await recebimentos
            .ListarDosEnviosAsync([geracao.Value!.Id], cancellationToken).ConfigureAwait(false);
        return Result<GeracaoDeEnvioDto>.Success(GeracaoDeEnvioDto.De(geracao.Value, registros));
    }
}
