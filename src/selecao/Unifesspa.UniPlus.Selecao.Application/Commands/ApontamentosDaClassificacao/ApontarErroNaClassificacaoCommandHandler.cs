namespace Unifesspa.UniPlus.Selecao.Application.Commands.ApontamentosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.ApontamentosDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Trava o processo e depois a banca, na ordem das outras operações que travam os dois, e só então confere o pedido e o grava.</summary>
public static class ApontarErroNaClassificacaoCommandHandler
{
    public static async Task<Result<ReciboDoApontamentoDto>> Handle(ApontarErroNaClassificacaoCommand command,
        IRegistroDoApontamentoDeErro registro, IProcessoSeletivoRepository processos,
        IComposicaoDaBancaRepository composicoes, IUnitOfWork unitOfWork, TimeProvider relogio, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(composicoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(relogio);
        await processos.TravarSemImpedirLinhasFilhasAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        await composicoes.TravarParaDecidirAsync(command.ProcessoSeletivoId, command.AtoAutorizado.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset instante = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ReciboDoApontamentoDto> resultado = await registro.RegistrarAsync(command, instante, cancellationToken).ConfigureAwait(false);
        return await ConfirmarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDoApontamentoDto>> ConfirmarAsync(
        Result<ReciboDoApontamentoDto> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (resultado.IsFailure)
            return resultado;
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<ReciboDoApontamentoDto>.Failure(new DomainError(
                ConcorrenciaErrorCodes.Conflito, "O processo mudou antes de o erro ser registrado. Repita a operação."));
        }
        return resultado;
    }
}
