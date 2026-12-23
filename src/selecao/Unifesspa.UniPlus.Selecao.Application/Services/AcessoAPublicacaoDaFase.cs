namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Decide quem publica um item previsto no edital: quem tem a permissão de publicar os documentos da fase na unidade que
/// conduz a fase do item na versão publicada vigente (ADR-0159). O item de uma etapa segue a fase que a contém.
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

        UnidadeDaFase? fase = await fases.DoItemPrevistoAsync(processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);

        // Sem fase não há unidade em que decidir, e nada se consulta nem se registra.
        return fase is null
            ? ResultadoDoAcesso.Negado
            : await verificador
                .ExigirAsync(PermissaoSelecao.DocumentosDaFasePublicar.Requisito, AcessoAoProcesso.ResourceDaFase(fase, processoId), cancellationToken)
                .ConfigureAwait(false);
    }

    /// <summary>A mesma decisão de <see cref="DecidirAsync"/>, com a recusa que o comando devolve.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<Result> ExigirAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await DecidirAsync(verificador, fases, processoId, itemPrevistoId, cancellationToken).ConfigureAwait(false);

        return acesso == ResultadoDoAcesso.Permitido
            ? Result.Success()
            : Result.Failure(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, PublicacaoPrevistaNaoEncontrada));
    }
}
