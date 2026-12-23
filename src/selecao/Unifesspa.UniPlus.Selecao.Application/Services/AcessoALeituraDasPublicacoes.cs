namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Decide quem lê as publicações de um processo: quem o acompanha na unidade dona lê todas, e quem publica os documentos de
/// uma fase, na unidade que a conduz na versão publicada vigente, lê as daquela fase e das etapas dela (ADR-0159).
/// </summary>
/// <remarks>
/// As permissões são alternativas de um mesmo pedido: avaliam-se todas e registra-se um só desfecho, para a pessoa que
/// alcança a fase não deixar registrada uma negativa na unidade dona. O processo inexistente não tem unidade em que decidir:
/// recebe a recusa de quem não alcança nada, sem registro.
/// </remarks>
public sealed class AcessoALeituraDasPublicacoes(
    IVerificadorDeAcesso verificador, IUnidadeDonaDoProcesso unidadesDonas, IUnidadeDaFaseNaVersaoVigente fasesPublicadas)
{
    /// <summary>O que a pessoa alcança do processo; quem não alcança fase alguma recebe a recusa do processo inexistente.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result<AlcanceDasPublicacoes>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken)
    {
        if (await unidadesDonas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is not { } unidadeDona)
        {
            return Result<AlcanceDasPublicacoes>.Failure(AcessoAoProcesso.NaoEncontrado());
        }

        IReadOnlyList<FaseDaVersaoPublicada> fases = await fasesPublicadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        Result<(bool NaUnidadeDona, HashSet<Guid> Fases)> permitidas = await DecidirAsync(
            (processoId, unidadeDona), ComUnidade(fases), AcessoAoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return permitidas.IsSuccess
            ? Result<AlcanceDasPublicacoes>.Success(new(permitidas.Value.NaUnidadeDona, [.. fases.Where(f => permitidas.Value.Fases.Contains(f.Id))]))
            : Result<AlcanceDasPublicacoes>.Failure(permitidas.Error!);
    }

    /// <summary>
    /// Se a pessoa lê as publicações do item previsto. Quem não as alcança recebe a recusa da publicação inexistente, seja
    /// porque falta a permissão, seja porque o processo ou o item não existe.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result> DoItemPrevistoAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken)
    {
        if (await unidadesDonas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is not { } unidadeDona)
        {
            return Result.Failure(ErrosDeAtoDoProcesso.NaoEncontrado());
        }

        UnidadeDaFase? fase = await fasesPublicadas.DoItemPrevistoAsync(processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);

        return await DecidirUmaPublicacaoAsync((processoId, unidadeDona), fase is null ? [] : [fase], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Se a pessoa lê o ato, pela fase que declara o item dele na versão publicada vigente. O ato inexistente é decidido como o
    /// que não é de fase alguma, só na unidade dona; quem não o alcança recebe a recusa do ato inexistente.
    /// </summary>
    /// <param name="ato">O ato do processo; nulo quando o processo não tem o ato pedido.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result> DoAtoAsync(Guid processoId, AtoDoProcesso? ato, CancellationToken cancellationToken)
    {
        if (await unidadesDonas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is not { } unidadeDona)
        {
            return Result.Failure(ErrosDeAtoDoProcesso.NaoEncontrado());
        }

        UnidadeDaFase[] fases = ato?.OcorrenciaDaPublicacao is { } ocorrencia
            ? ComUnidade((await fasesPublicadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false))
                .Where(f => f.ContemOLugarDe(ocorrencia.ItemDoEdital)))
            : [];

        return await DecidirUmaPublicacaoAsync((processoId, unidadeDona), fases, cancellationToken).ConfigureAwait(false);
    }

    private static UnidadeDaFase[] ComUnidade(IEnumerable<FaseDaVersaoPublicada> fases) =>
        [.. fases.Select(UnidadeDaFase.Da).OfType<UnidadeDaFase>()];

    private async Task<Result> DecidirUmaPublicacaoAsync(
        (Guid Id, Guid UnidadeDona) processo, UnidadeDaFase[] fases, CancellationToken cancellationToken)
    {
        Result<(bool NaUnidadeDona, HashSet<Guid> Fases)> permitidas = await DecidirAsync(
            processo, fases, ErrosDeAtoDoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return permitidas.IsSuccess ? Result.Success() : Result.Failure(permitidas.Error!);
    }

    private async Task<Result<(bool NaUnidadeDona, HashSet<Guid> Fases)>> DecidirAsync(
        (Guid Id, Guid UnidadeDona) processo, UnidadeDaFase[] fases, DomainError naoEncontrado, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso naUnidadeDona = await verificador.AvaliarAsync(
            PermissaoSelecao.ProcessosAcompanhar.Requisito, AcessoAoProcesso.ResourceDoProcesso(processo.UnidadeDona, processo.Id),
            cancellationToken).ConfigureAwait(false);
        List<(Guid FaseId, DecisaoDeAcesso Decisao)> nasFases = await AvaliarNasFasesAsync(processo.Id, fases, cancellationToken).ConfigureAwait(false);
        DecisaoDeAcesso[] decisoes = [naUnidadeDona, .. nasFases.Select(static f => f.Decisao)];
        await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso resultado = DesfechoCombinadoDoAcesso.De(decisoes);

        return resultado == ResultadoDoAcesso.Permitido
            ? Result<(bool, HashSet<Guid>)>.Success((
                naUnidadeDona is DecisaoPermitida, [.. nasFases.Where(static f => f.Decisao is DecisaoPermitida).Select(static f => f.FaseId)]))
            : Result<(bool, HashSet<Guid>)>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, naoEncontrado));
    }

    private async Task<List<(Guid FaseId, DecisaoDeAcesso Decisao)>> AvaliarNasFasesAsync(
        Guid processoId, UnidadeDaFase[] fases, CancellationToken cancellationToken)
    {
        List<(Guid FaseId, DecisaoDeAcesso Decisao)> decisoes = [];
        foreach (UnidadeDaFase fase in fases)
        {
            decisoes.Add((fase.FaseId, await verificador.AvaliarAsync(
                PermissaoSelecao.DocumentosDaFasePublicar.Requisito, AcessoAoProcesso.ResourceDaFase(fase, processoId), cancellationToken).ConfigureAwait(false)));
        }

        return decisoes;
    }
}
