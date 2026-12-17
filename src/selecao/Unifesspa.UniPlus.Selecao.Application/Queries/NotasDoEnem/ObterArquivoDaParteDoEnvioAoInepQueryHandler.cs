namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Commands.NotasDoEnem;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services.NotasDoEnem;

public static class ObterArquivoDaParteDoEnvioAoInepQueryHandler
{
    public static async Task<Result<ArquivoDaParteDoEnvioDto>> Handle(
        ObterArquivoDaParteDoEnvioAoInepQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        ArquivoDaParteDoEnvioAoInep arquivo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(arquivo);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.VersaoConfiguracaoAutorizadaId,
            exigeNotaDoEnem: false, cancellationToken).ConfigureAwait(false);
        return escopo.IsFailure ? Result<ArquivoDaParteDoEnvioDto>.Failure(escopo.Error!)
            : await arquivo.ObterAsync(query, cancellationToken).ConfigureAwait(false);
    }
}
