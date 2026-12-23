namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Interfaces;

using DTOs;

using Services;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Publica um produto declarado pela versão vigente do edital.</summary>
public static class PublicarProdutoDoEditalCommandHandler
{
    public static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarProdutoDoEditalCommand command,
        IProcessoSeletivoRepository processos,
        AcessoAPublicacaoDaFase acesso,
        PreparacaoDaPublicacaoDoProdutoDoEdital preparacao,
        PublicacaoDoAtoDoProcesso publicacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(preparacao);
        ArgumentNullException.ThrowIfNull(publicacao);
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        // Entre a decisão da rota e o bloqueio do processo, a concessão pode ter sido revogada ou a versão publicada, mudado.
        Result<UnidadeDaFase> fase = await acesso.ExigirAsync(command.ProcessoSeletivoId, command.ProdutoDoEditalId, cancellationToken).ConfigureAwait(false);
        return fase.IsFailure
            ? (Result<AtoPublicadoDto>.Failure(fase.Error!), [])
            : await PublicarAsync(command, fase.Value!.FaseId, preparacao, publicacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        PublicarProdutoDoEditalCommand command,
        Guid faseDoItem,
        PreparacaoDaPublicacaoDoProdutoDoEdital preparacao,
        PublicacaoDoAtoDoProcesso publicacao,
        CancellationToken cancellationToken)
    {
        Result<AtoAPublicar> ato = await preparacao.PrepararAsync(command, faseDoItem, cancellationToken).ConfigureAwait(false);
        return ato.IsFailure
            ? (Result<AtoPublicadoDto>.ValidationFailure(ato.Errors), [])
            : await publicacao.PublicarAsync(ato.Value!, cancellationToken).ConfigureAwait(false);
    }
}
