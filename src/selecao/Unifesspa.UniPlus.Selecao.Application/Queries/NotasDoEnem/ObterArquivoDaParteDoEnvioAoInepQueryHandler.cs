namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Errors;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.NotasDoEnem;

public static class ObterArquivoDaParteDoEnvioAoInepQueryHandler
{
    public static async Task<Result<ArquivoDaParteDoEnvioDto>> Handle(
        ObterArquivoDaParteDoEnvioAoInepQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ArquivoDaParteDoEnvioAoInep arquivo, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(arquivo);
        ArgumentNullException.ThrowIfNull(relogio);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.AtoAutorizado.VersaoConfiguracaoId,
            exigeNotaDoEnem: false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure) return Result<ArquivoDaParteDoEnvioDto>.Failure(escopo.Error!);
        DomainError? periodo = ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(
            escopo.Value!, query.AtoAutorizado.Fase.FaseId, relogio.GetUtcNow());
        return periodo is not null ? Result<ArquivoDaParteDoEnvioDto>.Failure(periodo)
            : await arquivo.ObterAsync(query, cancellationToken).ConfigureAwait(false);
    }
}
