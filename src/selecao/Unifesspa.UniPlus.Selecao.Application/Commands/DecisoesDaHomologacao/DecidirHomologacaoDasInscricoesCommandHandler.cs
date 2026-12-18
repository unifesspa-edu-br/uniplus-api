namespace Unifesspa.UniPlus.Selecao.Application.Commands.DecisoesDaHomologacao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.DecisoesDaHomologacao;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static partial class DecidirHomologacaoDasInscricoesCommandHandler
{
    public static async Task<Result<ReciboDasDecisoesDto>> Handle(DecidirHomologacaoDasInscricoesCommand command,
        IDecisaoDaHomologacaoDasInscricoes decisao, IProcessoSeletivoRepository processos,
        IComposicaoDaBancaRepository composicoes, IUnitOfWork unitOfWork, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(decisao);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(relogio);
        PedidoDaDecisao pedido = PedidoDaDecisao.De(command.Resultado, command.MotivoId, command.InscricaoIds, command.TextoComplementar);
        await processos.TravarSemImpedirLinhasFilhasAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ReciboDasDecisoesDto> resultado = await decisao.DecidirAsync(pedido, command.AtoAutorizado, command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        return await ConfirmarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDasDecisoesDto>> ConfirmarAsync(Result<ReciboDasDecisoesDto> resultado,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (resultado.IsFailure) return resultado;
        try { await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<ReciboDasDecisoesDto>.Failure(GravacaoDasDecisoes.Conflito());
        }
        return resultado;
    }
}
