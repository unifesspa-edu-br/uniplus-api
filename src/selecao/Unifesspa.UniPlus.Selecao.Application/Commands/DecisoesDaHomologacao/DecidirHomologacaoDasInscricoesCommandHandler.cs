namespace Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;

using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class DecidirHomologacaoDasInscricoesCommandHandler
{
    public static async Task<Result<ReciboDasDecisoesDto>> Handle(DecidirHomologacaoDasInscricoesCommand command,
        IDecisaoDaHomologacaoDasInscricoes decisao, IProcessoSeletivoRepository processos,
        IComposicaoDaBancaRepository composicoes, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(decisao);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(relogio);
        PedidoDaDecisao pedido = PedidoDaDecisao.De(command.Resultado, command.MotivoId, command.InscricaoIds, command.TextoComplementar);
        await processos.TravarSemImpedirLinhasFilhasAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        return await decisao.DecidirAsync(pedido, command.AtoAutorizado, command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
    }
}
