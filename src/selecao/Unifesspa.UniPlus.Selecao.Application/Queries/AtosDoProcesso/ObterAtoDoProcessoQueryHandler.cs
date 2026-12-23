namespace Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Consulta um ato do processo. O ato de outro processo e o que a pessoa não alcança respondem como inexistente: a consulta
/// não revela que o identificador existe. O ato é lido antes da decisão, que depende da fase dele; os documentos, só depois.
/// </summary>
public static class ObterAtoDoProcessoQueryHandler
{
    public static async Task<Result<AtoDoProcessoDto>> Handle(
        ObterAtoDoProcessoQuery query,
        AcessoALeituraDasPublicacoes acesso,
        IAtoDoProcessoRepository atoDoProcessoRepository,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        ICertameDivulgadoRepository certameDivulgadoRepository,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(atoDoProcessoRepository);
        ArgumentNullException.ThrowIfNull(documentoAPublicarRepository);
        ArgumentNullException.ThrowIfNull(certameDivulgadoRepository);

        Result<AtoDoProcesso> ato = await LocalizarAsync(query, acesso, atoDoProcessoRepository, cancellationToken)
            .ConfigureAwait(false);

        return ato.IsFailure
            ? Result<AtoDoProcessoDto>.Failure(ato.Error!)
            : Result<AtoDoProcessoDto>.Success(await ProjecaoDosAtosDoProcesso
                .ProjetarUmAsync(query.ProcessoSeletivoId, ato.Value!, documentoAPublicarRepository, certameDivulgadoRepository, cancellationToken)
                .ConfigureAwait(false));
    }

    private static async Task<Result<AtoDoProcesso>> LocalizarAsync(
        ObterAtoDoProcessoQuery query,
        AcessoALeituraDasPublicacoes acesso,
        IAtoDoProcessoRepository atoDoProcessoRepository,
        CancellationToken cancellationToken)
    {
        AtoDoProcesso? lido = await atoDoProcessoRepository.ObterComAnexosAsync(query.AtoId, cancellationToken).ConfigureAwait(false);
        AtoDoProcesso? ato = lido?.ProcessoSeletivoId == query.ProcessoSeletivoId ? lido : null;
        Result alcance = await acesso.DoAtoAsync(query.ProcessoSeletivoId, ato, cancellationToken).ConfigureAwait(false);
        if (alcance.IsFailure)
        {
            return Result<AtoDoProcesso>.Failure(alcance.Error!);
        }

        return ato is null ? Result<AtoDoProcesso>.Failure(ErrosDeAtoDoProcesso.NaoEncontrado()) : Result<AtoDoProcesso>.Success(ato);
    }
}
