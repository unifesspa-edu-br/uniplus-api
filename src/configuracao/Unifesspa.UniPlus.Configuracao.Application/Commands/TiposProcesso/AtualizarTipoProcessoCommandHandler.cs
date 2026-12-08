namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarTipoProcessoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoProcessoCommand command,
        ITipoProcessoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<(string Nome, string? Descricao)> validacao = TipoProcesso.ValidarCamposEditaveis(command.Nome, command.Descricao);
        TipoProcesso? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (tipo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(validacao.Errors, new DomainError(TipoProcessoErrorCodes.NaoEncontrado, "Tipo de processo seletivo não encontrado."));
        }

        return await AtualizarExistenteAsync(tipo, command, validacao.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        TipoProcesso tipo, AtualizarTipoProcessoCommand command, IReadOnlyList<FieldError> recusas,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        tipo.Atualizar(command.Nome, command.Descricao);
        return await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                TipoProcessoErrorCodes.ConflitoDeConcorrencia,
                "Este tipo de processo seletivo foi alterado concorrentemente. Tente novamente."));
        }

        return Result.Success();
    }
}
