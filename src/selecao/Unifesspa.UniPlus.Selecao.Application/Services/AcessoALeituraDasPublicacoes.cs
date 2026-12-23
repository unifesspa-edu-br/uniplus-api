namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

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

        UnidadeDaFase[] fases =
        [
            .. (await fasesPublicadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false))
                .Select(UnidadeDaFase.Da).OfType<UnidadeDaFase>(),
        ];

        return await DecidirAsync((processoId, unidadeDona), fases, AcessoAoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);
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
        Result<AlcanceDasPublicacoes> alcance = await DecidirAsync(
            (processoId, unidadeDona), fase is null ? [] : [fase], ErrosDeAtoDoProcesso.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return alcance.IsSuccess ? Result.Success() : Result.Failure(alcance.Error!);
    }

    private async Task<Result<AlcanceDasPublicacoes>> DecidirAsync(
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
            ? Result<AlcanceDasPublicacoes>.Success(new(
                naUnidadeDona is DecisaoPermitida, nasFases.Where(static f => f.Decisao is DecisaoPermitida).Select(static f => f.FaseId).ToHashSet()))
            : Result<AlcanceDasPublicacoes>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(resultado, naoEncontrado));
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
