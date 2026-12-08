namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposBanca;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarTipoBancaCommandHandler
{
    private static readonly DomainError NaoEncontrado = new(TipoBancaErrorCodes.NaoEncontrado, "Tipo de banca não encontrado.");

    public static async Task<Result> Handle(
        AtualizarTipoBancaCommand command,
        ITipoBancaRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<(string Nome, string? FaseTipica, string? Descricao, AtuacaoDoTipoDeBanca Atuacao)> camposResult =
            TipoBanca.ValidarCampos(command.Declaracao());

        TipoBanca? banca = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (banca is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(camposResult.Errors, NaoEncontrado);
        }

        return await AtualizarExistenteAsync(command, banca, camposResult.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarTipoBancaCommand command,
        TipoBanca banca,
        IReadOnlyList<FieldError> recusas,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result atualizado = banca.Atualizar(command.Declaracao());
        if (atualizado.IsFailure)
        {
            return atualizado;
        }
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
