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
/// uma fase, na unidade que a conduz na versão publicada vigente, lê as daquela fase e das etapas dela (ADR-0159). A lista dos
/// itens previstos abre também a quem consulta a classificação na unidade da fase, só com os itens que a decidem.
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
    public Task<Result<AlcanceDasPublicacoes>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken) =>
        AlcanceAsync(processoId, PublicarNas, cancellationToken);

    /// <summary>
    /// O que a pessoa alcança na lista dos itens previstos: além do que alcança do processo, os itens que decidem a
    /// classificação nas fases em cuja unidade a consulta. Quem não alcança fase alguma recebe a recusa do processo inexistente.
    /// </summary>
    /// <remarks>
    /// Das permissões concedidas registra-se a primeira avaliada, e a consulta da classificação é de dado pessoal, que exige
    /// registro: por ser a última, só o gera quando é ela que dá a entrada.
    /// </remarks>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public Task<Result<AlcanceDasPublicacoes>> DosItensPrevistosAsync(Guid processoId, CancellationToken cancellationToken) =>
        AlcanceAsync(processoId, static (id, fases) => [.. PublicarNas(id, fases), .. ConsultarAClassificacaoNas(id, fases)], cancellationToken);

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

    private static (PermissaoSelecao Permissao, ResourceContext Resource)[] PublicarNas(Guid processoId, UnidadeDaFase[] fases) =>
        [.. fases.Select(fase => (PermissaoSelecao.DocumentosDaFasePublicar, AcessoAoProcesso.ResourceDaFase(fase, processoId)))];

    private static (PermissaoSelecao Permissao, ResourceContext Resource)[] ConsultarAClassificacaoNas(Guid processoId, UnidadeDaFase[] fases) =>
        [.. fases.Select(fase => (PermissaoSelecao.ClassificacaoConsultar, AcessoAoProcesso.ResourceDaClassificacao(fase, processoId)))];

    private async Task<Result<AlcanceDasPublicacoes>> AlcanceAsync(
        Guid processoId, Func<Guid, UnidadeDaFase[], (PermissaoSelecao Permissao, ResourceContext Resource)[]> permissoesNasFases,
        CancellationToken cancellationToken)
    {
        if (await unidadesDonas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false) is not { } unidadeDona)
        {
            return Result<AlcanceDasPublicacoes>.Failure(AcessoAoProcesso.NaoEncontrado());
        }

        IReadOnlyList<FaseDaVersaoPublicada> fases = await fasesPublicadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        Result<DecisaoPermitida[]> permitidas = await DecidirAsync(
            (processoId, unidadeDona), permissoesNasFases(processoId, ComUnidade(fases)), AcessoAoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return permitidas.IsSuccess
            ? Result<AlcanceDasPublicacoes>.Success(Alcance(permitidas.Value!, fases))
            : Result<AlcanceDasPublicacoes>.Failure(permitidas.Error!);
    }

    private static AlcanceDasPublicacoes Alcance(DecisaoPermitida[] permitidas, IReadOnlyList<FaseDaVersaoPublicada> fases) => new(
        permitidas.Any(static p => p.Requisito.Permissao == PermissaoSelecao.ProcessosAcompanhar.Codigo),
        FasesCom(PermissaoSelecao.DocumentosDaFasePublicar, permitidas, fases),
        FasesCom(PermissaoSelecao.ClassificacaoConsultar, permitidas, fases));

    private static FaseDaVersaoPublicada[] FasesCom(
        PermissaoSelecao permissao, DecisaoPermitida[] permitidas, IReadOnlyList<FaseDaVersaoPublicada> fases) =>
        [.. fases.Where(fase => permitidas.Any(p => p.Requisito.Permissao == permissao.Codigo && p.Resource.ResourceId == fase.Id))];

    private async Task<Result> DecidirUmaPublicacaoAsync(
        (Guid Id, Guid UnidadeDona) processo, UnidadeDaFase[] fases, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida[]> permitidas = await DecidirAsync(
            processo, PublicarNas(processo.Id, fases), ErrosDeAtoDoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return permitidas.IsSuccess ? Result.Success() : Result.Failure(permitidas.Error!);
    }

    // Avalia acompanhar o processo na unidade dona e, depois, as permissões nas fases na ordem dada; a ordem escolhe o registro.
    private async Task<Result<DecisaoPermitida[]>> DecidirAsync(
        (Guid Id, Guid UnidadeDona) processo, (PermissaoSelecao Permissao, ResourceContext Resource)[] nasFases, DomainError naoEncontrado,
        CancellationToken cancellationToken)
    {
        List<DecisaoDeAcesso> decisoes = [];
        foreach ((PermissaoSelecao permissao, ResourceContext resource) in nasFases
            .Prepend((PermissaoSelecao.ProcessosAcompanhar, AcessoAoProcesso.ResourceDoProcesso(processo.UnidadeDona, processo.Id))))
        {
            decisoes.Add(await verificador.AvaliarAsync(permissao.Requisito, resource, cancellationToken).ConfigureAwait(false));
        }

        await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso resultado = DesfechoCombinadoDoAcesso.De(decisoes);

        return resultado == ResultadoDoAcesso.Permitido
            ? Result<DecisaoPermitida[]>.Success([.. decisoes.OfType<DecisaoPermitida>()])
            : Result<DecisaoPermitida[]>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, naoEncontrado));
    }
}
