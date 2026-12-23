namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Diz que documentos a publicar cada rota alcança (ADR-0159). A rota de uma fase alcança só o que foi enviado para ela. A
/// rota do processo, usada pela unidade dona, alcança o que não foi enviado para fase alguma e o das fases que a própria
/// unidade dona conduz na versão publicada vigente. Antes da primeira publicação não há versão, e ela alcança só o que não é
/// de fase.
/// </summary>
public sealed class AlcanceDosDocumentosAPublicar(
    IUnidadeDonaDoProcesso donos, IUnidadeDaFaseNaVersaoVigente fases, AcessoAPublicacaoDaFase naFase, IVerificadorDeAcesso verificador)
{
    /// <param name="processoId">O processo da rota.</param>
    /// <param name="faseDaRota">A fase da rota; nula na rota do processo.</param>
    /// <param name="cancellationToken">Cancela a leitura.</param>
    internal async Task<AlcanceDaRota> DaRotaAsync(Guid processoId, Guid? faseDaRota, CancellationToken cancellationToken)
    {
        Guid? dona = await donos.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        HashSet<Guid?> alcancadas = faseDaRota is null
            ? await SemFaseEDaUnidadeAsync(processoId, dona, cancellationToken).ConfigureAwait(false)
            : [faseDaRota];

        return new AlcanceDaRota(processoId, dona is not null, alcancadas);
    }

    /// <summary>
    /// O alcance para confirmar e remover, pedido com o processo já bloqueado: entre a decisão da rota e o bloqueio, a
    /// concessão pode ter sido revogada ou a unidade, mudado. A decisão da rota é refeita, na unidade da fase ou na dona.
    /// </summary>
    /// <param name="processoId">O processo da rota.</param>
    /// <param name="faseDaRota">A fase da rota; nula na rota do processo.</param>
    /// <param name="cancellationToken">Cancela a leitura.</param>
    internal async Task<Result<AlcanceDaRota>> ParaAlterarAsync(Guid processoId, Guid? faseDaRota, CancellationToken cancellationToken)
    {
        Result acesso = faseDaRota is { } faseId
            ? await naFase.ExigirNaFaseAsync(processoId, faseId, cancellationToken).ConfigureAwait(false)
            : await ExigirNaDonaAsync(processoId, cancellationToken).ConfigureAwait(false);
        return acesso.IsFailure
            ? Result<AlcanceDaRota>.Failure(acesso.Error!)
            : Result<AlcanceDaRota>.Success(await DaRotaAsync(processoId, faseDaRota, cancellationToken).ConfigureAwait(false));
    }

    private async Task<Result> ExigirNaDonaAsync(Guid processoId, CancellationToken cancellationToken) =>
        await donos.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is { } dona
            ? await AcessoAoProcesso.ExigirNaUnidadeAtualAsync(
                verificador, PermissaoSelecao.ProcessosPublicar, dona, processoId, cancellationToken).ConfigureAwait(false)
            : Result.Failure(AcessoAoProcesso.NaoEncontrado());

    private async Task<HashSet<Guid?>> SemFaseEDaUnidadeAsync(Guid processoId, Guid? unidade, CancellationToken cancellationToken)
    {
        IReadOnlyList<FaseDaVersaoPublicada> declaradas = await fases.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);

        return [null, .. declaradas.Select(UnidadeDaFase.Da).OfType<UnidadeDaFase>().Where(f => f.UnidadeId == unidade).Select(static f => f.FaseId)];
    }
}
