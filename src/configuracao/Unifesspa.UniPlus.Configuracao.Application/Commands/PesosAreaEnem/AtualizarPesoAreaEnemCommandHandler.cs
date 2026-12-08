namespace Unifesspa.UniPlus.Configuracao.Application.Commands.PesosAreaEnem;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarPesoAreaEnemCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarPesoAreaEnemCommand command,
        IPesoAreaEnemRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        IReadOnlyList<AreaInformada>? areas = AreasDoComando.ParaDominio(command.Areas);
        Result conferenciaDaDeclaracao = PesoAreaEnem.ValidarCamposDoPayload(areas, command.BaseLegal);

        return await AtualizarSeExistirAsync(command, areas, conferenciaDaDeclaracao, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarSeExistirAsync(
        AtualizarPesoAreaEnemCommand command,
        IReadOnlyList<AreaInformada>? areas,
        Result conferenciaDaDeclaracao, IPesoAreaEnemRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        PesoAreaEnem? peso = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (peso is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(conferenciaDaDeclaracao.Errors, new DomainError(PesoAreaEnemErrorCodes.NaoEncontrado, "Linha de pesos do ENEM não encontrada."));
        }

        if (conferenciaDaDeclaracao.IsFailure)
            return conferenciaDaDeclaracao;

        return await AplicarAsync(peso, areas, command.BaseLegal, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarAsync(PesoAreaEnem peso, IReadOnlyList<AreaInformada>? areas, string? baseLegal,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result atualizado = peso.Atualizar(areas, baseLegal);
        if (atualizado.IsSuccess)
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }

        return atualizado;
    }
}
