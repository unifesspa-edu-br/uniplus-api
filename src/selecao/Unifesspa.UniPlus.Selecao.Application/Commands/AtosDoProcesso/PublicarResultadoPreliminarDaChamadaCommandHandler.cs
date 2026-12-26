namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Publica o resultado preliminar consolidado de uma chamada.</summary>
/// <remarks>
/// Bloqueia o processo antes de qualquer leitura: quem registra parecer, encaminha convocado ou retifica o edital espera, e a segunda de duas
/// publicações simultâneas encontra a primeira gravada.
/// </remarks>
public static class PublicarResultadoPreliminarDaChamadaCommandHandler
{
    public static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarResultadoPreliminarDaChamadaCommand command,
        IProcessoSeletivoRepository processos,
        AcessoAPublicacaoDaChamada acesso,
        PreparacaoDaPublicacaoDoResultadoDaChamada preparacao,
        PublicacaoDoAtoDoProcesso publicacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(preparacao);
        ArgumentNullException.ThrowIfNull(publicacao);
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        // Só depois do bloqueio: enquanto o pedido espera, a concessão pode ser revogada ou a versão publicada, mudar.
        Result<Guid> fase = await acesso
            .ExigirAsync(command.ProcessoSeletivoId, command.ChamadaId, command.ProdutoId, cancellationToken).ConfigureAwait(false);
        return fase.IsFailure
            ? (Result<AtoPublicadoDto>.Failure(fase.Error!), [])
            : await PublicarAsync(command, fase.Value, preparacao, publicacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        PublicarResultadoPreliminarDaChamadaCommand command,
        Guid faseId,
        PreparacaoDaPublicacaoDoResultadoDaChamada preparacao,
        PublicacaoDoAtoDoProcesso publicacao,
        CancellationToken cancellationToken)
    {
        Result<AtoAPublicar> ato = await preparacao.PrepararAsync(command, faseId, cancellationToken).ConfigureAwait(false);
        return ato.IsFailure
            ? (Result<AtoPublicadoDto>.ValidationFailure(ato.Errors), [])
            : await publicacao.PublicarAsync(ato.Value!, cancellationToken).ConfigureAwait(false);
    }
}
