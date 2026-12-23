namespace Unifesspa.UniPlus.Selecao.Application.Commands.PareceresDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Trava o processo e depois a banca, na ordem das outras operações que travam os dois, e só então confere o pedido e grava os pareceres.
/// </summary>
public static class EmitirPareceresDaClassificacaoCommandHandler
{
    public static async Task<Result<ReciboDosPareceresDto>> Handle(EmitirPareceresDaClassificacaoCommand command,
        IEmissaoDosPareceresDaClassificacao emissao, IProcessoSeletivoRepository processos,
        IComposicaoDaBancaRepository composicoes, IUnitOfWork unitOfWork, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(emissao);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(relogio);
        await processos.TravarSemImpedirLinhasFilhasAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ReciboDosPareceresDto> resultado = await emissao.EmitirAsync(command, instante, cancellationToken).ConfigureAwait(false);
        return await ConfirmarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDosPareceresDto>> ConfirmarAsync(
        Result<ReciboDosPareceresDto> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (resultado.IsFailure)
            return resultado;
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || ParecerDaClassificacaoConstraintViolation.EhConflito(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<ReciboDosPareceresDto>.Failure(new DomainError(
                ConcorrenciaErrorCodes.Conflito, "A inscrição mudou antes de o parecer ser registrado. Repita a operação."));
        }
        return resultado;
    }
}
