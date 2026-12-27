namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Publica o resultado definitivo de uma chamada.</summary>
public static class PublicarResultadoDefinitivoDaChamadaCommandHandler
{
    public static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarResultadoDefinitivoDaChamadaCommand command, IProcessoSeletivoRepository processos,
        AcessoAPublicacaoDaChamada acesso, PreparacaoDaPublicacaoDoDefinitivoDaChamada preparacao,
        PublicacaoDoAtoDoProcesso publicacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(acesso);
        ArgumentNullException.ThrowIfNull(preparacao);
        ArgumentNullException.ThrowIfNull(publicacao);
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<Guid> fase = await acesso.ExigirAsync(command.ProcessoSeletivoId, command.ChamadaId, command.ProdutoId, cancellationToken).ConfigureAwait(false);
        return fase.IsFailure ? (Result<AtoPublicadoDto>.Failure(fase.Error!), [])
            : await PublicarAsync(command, fase.Value, preparacao, publicacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        PublicarResultadoDefinitivoDaChamadaCommand command, Guid faseId, PreparacaoDaPublicacaoDoDefinitivoDaChamada preparacao,
        PublicacaoDoAtoDoProcesso publicacao, CancellationToken cancellationToken)
    {
        Result<AtoAPublicar> ato = await preparacao.PrepararAsync(command, faseId, cancellationToken).ConfigureAwait(false);
        if (ato.IsFailure) return (Result<AtoPublicadoDto>.ValidationFailure(ato.Errors), []);
        (Result<AtoPublicadoDto> resposta, IEnumerable<object> eventos) = await publicacao.PublicarAsync(ato.Value!, cancellationToken).ConfigureAwait(false);
        return resposta.IsFailure ? (resposta, eventos) : (resposta,
            [.. eventos, new ResultadoDefinitivoDaChamadaPublicadoEvent(command.ProcessoSeletivoId, command.ChamadaId, resposta.Value!.AtoId, ato.Value!.PublicadoEm)]);
    }
}
