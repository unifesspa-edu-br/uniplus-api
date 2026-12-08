namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposFase;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarTipoFaseCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoFaseCommand command,
        ITipoFaseRepository repository,
        IUnidadeReader unidadeReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unidadeReader);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result recusa = ValidarOQueNaoDependeDoCodigo(command);
        TipoFase? fase = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (fase is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(recusa.Errors, new DomainError(TipoFaseErrorCodes.NaoEncontrado, "Tipo de fase não encontrado."));
        }

        return await AtualizarExistenteAsync(fase, command, unidadeReader, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static Result ValidarOQueNaoDependeDoCodigo(AtualizarTipoFaseCommand command) =>
        TipoFase.ValidarOQueNaoDependeDoCodigo(
            command.Nome, command.Descricao, command.BaseLegal, command.OrigemData, command.Sinalizadores());

    private static async Task<Result> AtualizarExistenteAsync(
        TipoFase fase,
        AtualizarTipoFaseCommand command,
        IUnidadeReader unidadeReader,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        Result<UnidadeSugerida?> unidade = await UnidadeSugeridaResolver
            .ResolverTrocaAsync(fase.UnidadeSugerida, command.UnidadeSugeridaId, unidadeReader, cancellationToken)
            .ConfigureAwait(false);
        Result campos = fase.ValidarEdicao(command.Nome, command.Descricao, command.BaseLegal, command.OrigemData, command.Sinalizadores());
        FieldError[] erros = [.. campos.Errors, .. unidade.Errors];
        if (erros.Length > 0)
        {
            return Result.ValidationFailure(erros);
        }

        return await AplicarEGravarAsync(fase, command, unidade.Value, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarEGravarAsync(
        TipoFase fase, AtualizarTipoFaseCommand command, UnidadeSugerida? unidade,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result atualizado = fase.Atualizar(command.Nome, command.Descricao, command.BaseLegal, command.OrigemData, command.Sinalizadores());
        if (atualizado.IsFailure)
        {
            return atualizado;
        }
        fase.DefinirUnidadeSugerida(unidade);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }

}
