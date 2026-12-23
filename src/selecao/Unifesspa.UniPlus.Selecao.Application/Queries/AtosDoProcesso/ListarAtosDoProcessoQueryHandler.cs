namespace Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lista os atos do processo que a pessoa alcança, do mais recente para o mais antigo, com os documentos.
/// </summary>
/// <remarks>
/// A fonte é só o registro do ato do processo, que o edital de abertura e o de retificação também
/// têm: tipo, número, data e assinante de todos vêm do mesmo lugar. O acesso se decide antes de ler os atos, e os documentos
/// lidos são só os dos atos alcançados.
/// </remarks>
public static class ListarAtosDoProcessoQueryHandler
{
    public static async Task<Result<ListarAtosDoProcessoResult>> Handle(
        ListarAtosDoProcessoQuery query,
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

        Result<AlcanceDasPublicacoes> alcance = await acesso.DoProcessoAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return alcance.IsFailure
            ? Result<ListarAtosDoProcessoResult>.Failure(alcance.Error!)
            : Result<ListarAtosDoProcessoResult>.Success(new ListarAtosDoProcessoResult(await AtosComDocumentosAsync(
                query.ProcessoSeletivoId, alcance.Value!, atoDoProcessoRepository, documentoAPublicarRepository, certameDivulgadoRepository, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>
    /// Lista os atos na ordem do repositório (instante de gravação decrescente, ato como desempate) e os projeta com os
    /// documentos. Reordenar aqui desfaria o que o contrato do repositório promete.
    /// </summary>
    private static async Task<AtoDoProcessoDto[]> AtosComDocumentosAsync(
        Guid processoId,
        AlcanceDasPublicacoes alcance,
        IAtoDoProcessoRepository atoDoProcessoRepository,
        IDocumentoAPublicarRepository documentoAPublicarRepository,
        ICertameDivulgadoRepository certameDivulgadoRepository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AtoDoProcesso> atos = await atoDoProcessoRepository
            .ListarDoProcessoAsync(processoId, cancellationToken)
            .ConfigureAwait(false);

        return await ProjecaoDosAtosDoProcesso
            .ProjetarAsync(processoId, [.. atos.Where(alcance.AlcancaOAto)], documentoAPublicarRepository, certameDivulgadoRepository, cancellationToken)
            .ConfigureAwait(false);
    }
}
