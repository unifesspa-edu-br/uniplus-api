namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide quem publica um item previsto no edital: quem tem a permissão de publicar os documentos da fase na unidade que
/// conduz a fase do item na versão publicada vigente (ADR-0159). O item de uma etapa segue a fase que a contém. A mesma
/// permissão, na unidade da fase, decide quem altera os arquivos dos atos dela.
/// </summary>
/// <remarks>
/// O processo inexistente, o item que a versão não declara, a fase que não se resolve e a falta de permissão têm a mesma
/// recusa, para a resposta não revelar a quem não pode publicar o que o processo declara. A unidade dona do processo não
/// substitui a da fase em nenhum desses casos. A identidade incompleta só é recusada como tal quando a fase se resolve.
/// </remarks>
public sealed class AcessoAPublicacaoDaFase(IVerificadorDeAcesso verificador, IUnidadeDaFaseNaVersaoVigente fases)
{
    /// <summary>A recusa única de quem não alcança a publicação prevista, exista ela ou não.</summary>
    public static DomainError PublicacaoPrevistaNaoEncontrada { get; } = new(
        AtoDoProcessoErrorCodes.ProdutoNaoDeclarado,
        "A publicação prevista não foi encontrada. Só se publica o que a versão atual do edital declara. Para publicar outro item, retifique o edital.");

    /// <summary>Decide o pedido de publicar o item e registra a negativa pela política de registro de acessos.</summary>
    /// <remarks>Recebe o verificador e a leitura das fases prontos, para o filtro da rota decidir sem construir o serviço.</remarks>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public static async Task<ResultadoDoAcesso> DecidirAsync(
        IVerificadorDeAcesso verificador,
        IUnidadeDaFaseNaVersaoVigente fases,
        Guid processoId,
        Guid itemPrevistoId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        ArgumentNullException.ThrowIfNull(fases);

        (_, ResultadoDoAcesso acesso) = await AvaliarAsync(verificador, fases, processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);

        return acesso;
    }

    /// <summary>
    /// A mesma decisão de <see cref="DecidirAsync"/>, com a recusa que o comando devolve ou a fase em que o acesso foi
    /// permitido, para o comando seguir com ela sem ler a versão publicada de novo.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result<UnidadeDaFase>> ExigirAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken)
    {
        (UnidadeDaFase? fase, ResultadoDoAcesso acesso) = await AvaliarAsync(verificador, fases, processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result<UnidadeDaFase>.Success(fase!)
            : Result<UnidadeDaFase>.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, PublicacaoPrevistaNaoEncontrada));
    }

    /// <summary>
    /// A decisão sobre a fase, para quem altera os arquivos dos atos dela com o processo já bloqueado. A recusa é a do processo
    /// inexistente, como a da rota da fase.
    /// </summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result> ExigirNaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaFaseAsync(
            verificador, fases, processoId, faseId, PermissaoSelecao.DocumentosDaFasePublicar.Requisito, cancellationToken).ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result.Success()
            : Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AcessoAoProcesso.NaoEncontrado()));
    }

    private static async Task<(UnidadeDaFase? Fase, ResultadoDoAcesso Acesso)> AvaliarAsync(
        IVerificadorDeAcesso verificador, IUnidadeDaFaseNaVersaoVigente fases, Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken)
    {
        UnidadeDaFase? fase = await fases.DoItemPrevistoAsync(processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);
        ResultadoDoAcesso acesso = await AcessoAoProcesso.ExigirNaUnidadeDaFaseAsync(
            verificador, fase, processoId, PermissaoSelecao.DocumentosDaFasePublicar.Requisito, cancellationToken).ConfigureAwait(false);

        return (fase, acesso);
    }
}
