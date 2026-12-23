namespace Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using DTOs.Comprovantes;

using Kernel.Results;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>
/// Envia ou corrige a inscrição do titular e confirma todas as evidências na mesma transação. Toma em modo compartilhado a trava do
/// processo e a do cálculo da classificação antes de qualquer leitura (UNI-REQ-0382): quem obtém a trava primeiro decide primeiro.
/// Se a inscrição vence, a retificação e o cálculo esperam e veem a inscrição; se a retificação vence, a inscrição é decidida sobre
/// a versão nova e o fim prorrogado.
/// </summary>
public static class SubmeterInscricaoCommandHandler
{
    public static async Task<Result<ReciboDaInscricaoDto>> Handle(
        SubmeterInscricaoCommand command,
        IProcessoSeletivoRepository processos,
        InscricaoDoDono inscricaoDoDono,
        SubmissaoDaInscricao submissao,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(inscricaoDoDono);
        ArgumentNullException.ThrowIfNull(submissao);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaMudarAInscricaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<Inscricao> inscricao = await inscricaoDoDono.ObterAtivaAsync(
            command.ProcessoSeletivoId, "enviar a inscrição", cancellationToken).ConfigureAwait(false);
        return inscricao.IsFailure
            ? Result<ReciboDaInscricaoDto>.Failure(inscricao.Error!)
            : await SubmeterEConfirmarAsync(inscricao.Value!, command, submissao, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDaInscricaoDto>> SubmeterEConfirmarAsync(
        Inscricao inscricao, SubmeterInscricaoCommand command, SubmissaoDaInscricao submissao,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<ReciboDaInscricaoDto> resultado = await submissao.SubmeterAsync(inscricao, command, cancellationToken).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }
        return await ConfirmarAsync(resultado, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDaInscricaoDto>> ConfirmarAsync(
        Result<ReciboDaInscricaoDto> resultado, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == Unifesspa.UniPlus.Selecao.Application.Abstractions.IConclusoesDeFase.NomeDaChavePrimaria)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<ReciboDaInscricaoDto>.Failure(new DomainError(
                InscricaoErrorCodes.ConflitoDeConcorrencia, "Esta inscrição foi alterada concorrentemente. Tente novamente."));
        }
    }
}
