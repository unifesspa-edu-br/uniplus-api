namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Abstractions;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Services;
using Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>O detalhe de um lote de notas do ENEM, com as ocorrências.</summary>
public static class ObterLoteDeNotasQueryHandler
{
    public static async Task<Result<LoteDeNotasDoEnemDto>> Handle(
        ObterLoteDeNotasQuery query,
        ResolvedorDoEscopoDeNotasDoEnem escopos,
        ILoteDeNotasDoEnemRepository lotes,
        DetalheDoLoteDeNotasMontador detalhes,
        AcessoAosIdentificadoresDoInscritoPeloInep acesso,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(lotes);
        ArgumentNullException.ThrowIfNull(detalhes);
        ArgumentNullException.ThrowIfNull(acesso);

        Result<EscopoDeNotasDoEnem> escopo = await escopos
            .ResolverAsync(
                query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.VersaoConfiguracaoAutorizadaId,
                exigeNotaDoEnem: false,
                cancellationToken)
            .ConfigureAwait(false);
        return escopo.IsFailure ? Result<LoteDeNotasDoEnemDto>.Failure(escopo.Error!)
            : await ConsultarAsync(query, lotes, detalhes, acesso, escopo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<LoteDeNotasDoEnemDto>> ConsultarAsync(ObterLoteDeNotasQuery query,
        ILoteDeNotasDoEnemRepository lotes, DetalheDoLoteDeNotasMontador detalhes,
        AcessoAosIdentificadoresDoInscritoPeloInep acesso, EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
    {

        LoteDeNotasDoEnem? lote = await lotes
            .ObterComOcorrenciasAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.LoteId, cancellationToken)
            .ConfigureAwait(false);
        if (lote is null)
        {
            return Result<LoteDeNotasDoEnemDto>.Failure(new DomainError(
                NotasDoEnemErrorCodes.LoteNaoEncontrado,
                "O lote informado não pertence a esta edição do processo."));
        }

        DecisaoPermitida? decisao = await acesso.DecidirIdentificadorAsync(escopo, cancellationToken).ConfigureAwait(false);
        return Result<LoteDeNotasDoEnemDto>.Success(await detalhes.MontarAsync(lote, decisao, cancellationToken).ConfigureAwait(false));
    }
}
