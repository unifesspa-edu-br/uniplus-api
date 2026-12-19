namespace Unifesspa.UniPlus.Selecao.Application.Commands.ConflitosDoInep;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class DecidirConflitoDoRetornoDoInepCommandHandler
{
    public static async Task<Result<DecisaoVigenteDoConflitoDto>> Handle(DecidirConflitoDoRetornoDoInepCommand command,
        OrquestradorDaDecisaoDoConflito orquestrador, IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(orquestrador);
        ArgumentNullException.ThrowIfNull(processos);
        Result<TextoSensivel> justificativa = new PedidoDaDecisaoDoConflito(command.NumeroDaLinha, command.Justificativa).ConferirJustificativa();
        await processos.TravarAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        return await orquestrador.DecidirAsync(command, justificativa, cancellationToken).ConfigureAwait(false);
    }
}
